using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using SystemInspector.Models;

namespace SystemInspector.Services;

public sealed class TcpConnectionInfo
{
    public string Protocol { get; set; } = "TCP";
    public string LocalEndpoint { get; set; } = string.Empty;
    public string RemoteEndpoint { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public int Pid { get; set; }
    public string ProcessName { get; set; } = string.Empty;
}

public sealed class TempCleanResult
{
    public int DeletedFiles { get; set; }
    public int SkippedFiles { get; set; }
    public double FreedMb { get; set; }
}

public static class NetworkPortsAndCleanService
{
    private const int AF_INET = 2;
    private const int TCP_TABLE_OWNER_PID_ALL = 5;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable,
        ref int pdwSize,
        bool bOrder,
        int ulAf,
        int tableClass,
        uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public byte localPort1, localPort2, localPort3, localPort4;
        public uint remoteAddr;
        public byte remotePort1, remotePort2, remotePort3, remotePort4;
        public uint owningPid;

        public int LocalPort => (localPort1 << 8) | localPort2;
        public int RemotePort => (remotePort1 << 8) | remotePort2;
    }

    public static List<TcpConnectionInfo> GetActiveTcpConnections()
    {
        var list = new List<TcpConnectionInfo>();
        var procNames = new Dictionary<int, string>();
        foreach (var p in Process.GetProcesses())
        {
            try { procNames[p.Id] = p.ProcessName; } catch { }
            finally { p.Dispose(); }
        }

        int buffSize = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref buffSize, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
        if (buffSize <= 0) return list;

        IntPtr ptr = Marshal.AllocHGlobal(buffSize);
        try
        {
            uint ret = GetExtendedTcpTable(ptr, ref buffSize, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
            if (ret != 0) return list;

            int rowCount = Marshal.ReadInt32(ptr);
            IntPtr rowPtr = IntPtr.Add(ptr, 4);
            int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

            for (int i = 0; i < rowCount; i++)
            {
                var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                rowPtr = IntPtr.Add(rowPtr, rowSize);

                int pid = (int)row.owningPid;
                string pName = procNames.TryGetValue(pid, out string? n) ? n : $"PID {pid}";
                string localIp = new IPAddress(row.localAddr).ToString();
                string remoteIp = new IPAddress(row.remoteAddr).ToString();

                list.Add(new TcpConnectionInfo
                {
                    Protocol = "TCP",
                    LocalEndpoint = $"{localIp}:{row.LocalPort}",
                    RemoteEndpoint = row.RemotePort == 0 ? "—" : $"{remoteIp}:{row.RemotePort}",
                    State = MapTcpState(row.state),
                    Pid = pid,
                    ProcessName = pName
                });
            }
        }
        finally { Marshal.FreeHGlobal(ptr); }

        return list.OrderBy(c => c.State == "LISTENING" ? 0 : 1).ThenBy(c => c.ProcessName).Take(250).ToList();
    }

    public static TempCleanResult CleanTempFiles()
    {
        var result = new TempCleanResult();
        string[] folders =
        {
            Path.GetTempPath(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
        };

        long freedBytes = 0;
        foreach (string folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(folder)) continue;
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        long len = fi.Length;
                        fi.Delete();
                        freedBytes += len;
                        result.DeletedFiles++;
                    }
                    catch
                    {
                        result.SkippedFiles++;
                    }
                }
            }
            catch { }
        }

        result.FreedMb = freedBytes / (1024.0 * 1024.0);
        return result;
    }

    public static List<string> CompareWithCsv(string csvPath, HardwareSnapshot current)
    {
        var diffs = new List<string>();
        var oldMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (string raw in File.ReadLines(csvPath).Skip(1))
        {
            string[] parts = raw.Split(';');
            if (parts.Length < 4) continue;
            string key = $"{parts[0]}|{parts[1]}|{parts[2]}";
            oldMap[key] = parts[3];
        }

        var newMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in current.AllRows)
        {
            string key = $"{r.Category}|{r.Component}|{r.Name}";
            newMap[key] = r.Value;
        }

        foreach (var kv in newMap)
        {
            if (!oldMap.TryGetValue(kv.Key, out string? oldVal))
                diffs.Add($"[+] {kv.Key.Replace('|', ' ')}: {kv.Value}");
            else if (!string.Equals(oldVal, kv.Value, StringComparison.Ordinal))
                diffs.Add($"[~] {kv.Key.Replace('|', ' ')}:\n    OLD: {oldVal}\n    NEW: {kv.Value}");
        }

        foreach (var kv in oldMap)
        {
            if (!newMap.ContainsKey(kv.Key))
                diffs.Add($"[-] {kv.Key.Replace('|', ' ')}: {kv.Value}");
        }

        return diffs;
    }

    private static string MapTcpState(uint s) => s switch
    {
        1 => "CLOSED",
        2 => "LISTENING",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => s.ToString()
    };
}
