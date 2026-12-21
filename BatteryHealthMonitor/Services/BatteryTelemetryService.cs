using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using BatteryHealthMonitor.Models;
using BatteryHealthMonitor.Native;

namespace BatteryHealthMonitor.Services;

public sealed class BatteryTelemetryService
{
    private readonly DeviceIdentityService _identityService = new();
    private int _demoTick;

    public SystemPowerSummary CollectLiveSnapshot()
    {
        var summary = new SystemPowerSummary
        {
            CapturedAt = DateTime.Now,
            IsSimulated = false,
            DeviceIdentity = _identityService.GetDeviceIdentity()
        };

        // 1. System power status
        if (Win32BatteryInterop.GetSystemPowerStatus(out var sps))
        {
            summary.AcLineStatus = sps.ACLineStatus;
            summary.BatteryFlag = sps.BatteryFlag;
            summary.BatteryLifePercent = sps.BatteryLifePercent;
            summary.SystemStatusFlag = sps.SystemStatusFlag;
            summary.BatteryLifeTimeSeconds = sps.BatteryLifeTime;
            summary.BatteryFullLifeTimeSeconds = sps.BatteryFullLifeTime;
        }

        // 2. Power schemes
        LoadPowerSchemes(summary);

        // 3. System power capabilities
        if (Win32BatteryInterop.GetPwrCapabilities(out var caps))
        {
            summary.Capabilities = new SystemPowerCapabilitiesInfo
            {
                PowerButtonPresent = caps.PowerButtonPresent,
                SleepButtonPresent = caps.SleepButtonPresent,
                LidPresent = caps.LidPresent,
                SystemS1 = caps.SystemS1,
                SystemS2 = caps.SystemS2,
                SystemS3 = caps.SystemS3,
                SystemS4 = caps.SystemS4,
                SystemS5 = caps.SystemS5,
                HiberFilePresent = caps.HiberFilePresent,
                FullWake = caps.FullWake,
                VideoDimPresent = caps.VideoDimPresent,
                ApmPresent = caps.ApmPresent,
                UpsPresent = caps.UpsPresent,
                ThermalControl = caps.ThermalControl,
                ProcessorThrottle = caps.ProcessorThrottle,
                ProcessorMinThrottle = caps.ProcessorMinThrottle,
                ProcessorMaxThrottle = caps.ProcessorMaxThrottle,
                FastSystemS4 = caps.FastSystemS4,
                AoAc = caps.AoAc,
                SystemBatteriesPresent = caps.SystemBatteriesPresent,
                BatteriesAreShortTerm = caps.BatteriesAreShortTerm
            };
        }

        // 4. Per-CPU power info
        LoadCpuPowerInfo(summary);

        // 5. Physical batteries via SetupAPI + IOCTL_BATTERY_*
        try
        {
            var batteries = EnumeratePhysicalBatteries();
            foreach (var bat in batteries)
                BatteryCompatibilityService.EnrichBatteryIdentity(bat, summary.DeviceIdentity);
            summary.Batteries.AddRange(batteries);
            summary.HasPhysicalBattery = batteries.Count > 0;

            if (!summary.HasPhysicalBattery)
            {
                summary.StatusMessage =
                    "Nie wykryto fizycznej baterii w tym urządzeniu (komputer stacjonarny lub maszyna wirtualna). " +
                    "Możesz włączyć tryb podglądu (Demo), aby przetestować wykresy i prognozy.";
            }
        }
        catch (Exception ex)
        {
            summary.HasPhysicalBattery = false;
            summary.StatusMessage = $"Nie udało się odczytać telemetrii baterii: {ex.Message}";
        }

        return summary;
    }

    public SystemPowerSummary CreateDemoSnapshot()
    {
        _demoTick++;
        double wave = Math.Sin(_demoTick * 0.45);
        double drainMw = 11400 + wave * 2800 + Math.Cos(_demoTick * 0.23) * 1400;
        bool isCharging = (_demoTick / 25) % 2 == 1;
        int signedRateMw = isCharging ? (int)(drainMw * 2.1) : -(int)drainMw;

        uint design = 57000;
        uint full = 48160; // ~84.5% health / 15.5% wear
        double baseCharge = 0.68 - (_demoTick % 30) * 0.002;
        if (isCharging) baseCharge += 0.06;
        uint remaining = (uint)Compat.Clamp(full * baseCharge, 5000, full);

        var summary = new SystemPowerSummary
        {
            CapturedAt = DateTime.Now,
            IsSimulated = true,
            HasPhysicalBattery = true,
            DeviceIdentity = _identityService.CreateDemoDeviceIdentity(),
            StatusMessage = "Tryb demonstracyjny aktywny — wyświetlane są realistyczne dane przykładowe.",
            AcLineStatus = isCharging ? (byte)1 : (byte)0,
            BatteryFlag = isCharging ? (byte)8 : (byte)1,
            BatteryLifePercent = (byte)Compat.Clamp((int)(remaining * 100.0 / full), 0, 100),
            SystemStatusFlag = 0,
            BatteryLifeTimeSeconds = isCharging ? 0xFFFFFFFF : (uint)(remaining * 3600.0 / Math.Abs(signedRateMw)),
            BatteryFullLifeTimeSeconds = (uint)(full * 3600.0 / Math.Max(1000, Math.Abs(signedRateMw))),
            ActivePowerSchemeName = "Zrównoważony",
            PowerSchemes = new List<PowerSchemeInfo>
            {
                new() { Id = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), Name = "Zrównoważony", IsActive = true },
                new() { Id = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"), Name = "Oszczędzanie energii", IsActive = false },
                new() { Id = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), Name = "Wysoka wydajność", IsActive = false }
            },
            Capabilities = new SystemPowerCapabilitiesInfo
            {
                PowerButtonPresent = true,
                SleepButtonPresent = false,
                LidPresent = true,
                SystemS3 = false,
                SystemS4 = true,
                SystemS5 = true,
                HiberFilePresent = true,
                FullWake = true,
                VideoDimPresent = true,
                ThermalControl = true,
                ProcessorThrottle = true,
                ProcessorMinThrottle = 5,
                ProcessorMaxThrottle = 100,
                FastSystemS4 = true,
                AoAc = true,
                SystemBatteriesPresent = true
            }
        };

        // Populate CPU power info (real if available)
        LoadCpuPowerInfo(summary);

        summary.Batteries.Add(new BatteryDeviceInfo
        {
            Index = 0,
            DeviceName = "L21M4PF0 (Demo)",
            Manufacturer = "SMP / SimBattery",
            SerialNumber = "4281-DEMO-2024",
            Chemistry = "Li-Ion (LiP)",
            UniqueId = "DEMO-BAT-001",
            ManufactureDate = new DateTime(2024, 3, 14),
            Technology = 1,
            IsSystemBattery = true,
            IsRelativeCapacity = false,
            DesignCapacityMwh = design,
            FullChargedCapacityMwh = full,
            RemainingCapacityMwh = remaining,
            VoltageMv = (uint)(15620 + wave * 120),
            RateMw = signedRateMw,
            CycleCount = 264,
            TemperatureC = 32.4 + Math.Abs(wave) * 2.1,
            DefaultAlert1Mwh = (uint)(full * 0.06),
            DefaultAlert2Mwh = (uint)(full * 0.15),
            PowerStateFlags = isCharging ? 0x00000005u : 0x00000002u,
            EstimatedTimeSeconds = isCharging ? 0xFFFFFFFF : (uint)(remaining * 3600.0 / Math.Abs(signedRateMw))
        });

        return summary;
    }

    private static List<BatteryDeviceInfo> EnumeratePhysicalBatteries()
    {
        var result = new List<BatteryDeviceInfo>();
        Guid guid = Win32BatteryInterop.GUID_DEVCLASS_BATTERY;

        IntPtr hDevInfo = Win32BatteryInterop.SetupDiGetClassDevs(
            ref guid,
            IntPtr.Zero,
            IntPtr.Zero,
            Win32BatteryInterop.DIGCF_PRESENT | Win32BatteryInterop.DIGCF_DEVICEINTERFACE);

        if (hDevInfo == Win32BatteryInterop.INVALID_HANDLE_VALUE)
            return result;

        try
        {
            uint index = 0;
            while (true)
            {
                var did = new Win32BatteryInterop.SP_DEVICE_INTERFACE_DATA
                {
                    cbSize = (uint)Marshal.SizeOf<Win32BatteryInterop.SP_DEVICE_INTERFACE_DATA>()
                };

                if (!Win32BatteryInterop.SetupDiEnumDeviceInterfaces(hDevInfo, IntPtr.Zero, ref guid, index, ref did))
                    break;

                Win32BatteryInterop.SetupDiGetDeviceInterfaceDetail(
                    hDevInfo, ref did, IntPtr.Zero, 0, out uint requiredSize, IntPtr.Zero);

                if (requiredSize > 0)
                {
                    IntPtr detailPtr = Marshal.AllocHGlobal((int)requiredSize);
                    try
                    {
                        // cbSize for SP_DEVICE_INTERFACE_DETAIL_DATA is 8 on 64-bit, 6 on 32-bit (Unicode)
                        Marshal.WriteInt32(detailPtr, IntPtr.Size == 8 ? 8 : 6);

                        if (Win32BatteryInterop.SetupDiGetDeviceInterfaceDetail(
                                hDevInfo, ref did, detailPtr, requiredSize, out _, IntPtr.Zero))
                        {
                            string? devicePath = Marshal.PtrToStringUni(IntPtr.Add(detailPtr, 4));
                            if (!string.IsNullOrWhiteSpace(devicePath))
                            {
                                var battery = QueryBatteryDevice(devicePath, (int)index);
                                if (battery != null)
                                    result.Add(battery);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailPtr);
                    }
                }

                index++;
            }
        }
        finally
        {
            Win32BatteryInterop.SetupDiDestroyDeviceInfoList(hDevInfo);
        }

        return result;
    }

    private static BatteryDeviceInfo? QueryBatteryDevice(string devicePath, int index)
    {
        IntPtr handle = Win32BatteryInterop.CreateFile(
            devicePath,
            Win32BatteryInterop.GENERIC_READ | Win32BatteryInterop.GENERIC_WRITE,
            Win32BatteryInterop.FILE_SHARE_READ | Win32BatteryInterop.FILE_SHARE_WRITE,
            IntPtr.Zero,
            Win32BatteryInterop.OPEN_EXISTING,
            Win32BatteryInterop.FILE_ATTRIBUTE_NORMAL,
            IntPtr.Zero);

        if (handle == Win32BatteryInterop.INVALID_HANDLE_VALUE)
        {
            // Fallback to read-only access
            handle = Win32BatteryInterop.CreateFile(
                devicePath,
                Win32BatteryInterop.GENERIC_READ,
                Win32BatteryInterop.FILE_SHARE_READ | Win32BatteryInterop.FILE_SHARE_WRITE,
                IntPtr.Zero,
                Win32BatteryInterop.OPEN_EXISTING,
                Win32BatteryInterop.FILE_ATTRIBUTE_NORMAL,
                IntPtr.Zero);
        }

        if (handle == Win32BatteryInterop.INVALID_HANDLE_VALUE)
            return null;

        try
        {
            uint batteryTag = 0;
            IntPtr inPtr = Marshal.AllocHGlobal(sizeof(uint));
            IntPtr outPtr = Marshal.AllocHGlobal(sizeof(uint));
            try
            {
                Marshal.WriteInt32(inPtr, 0); // timeout = 0
                if (!Win32BatteryInterop.DeviceIoControl(
                        handle,
                        Win32BatteryInterop.IOCTL_BATTERY_QUERY_TAG,
                        inPtr, sizeof(uint),
                        outPtr, sizeof(uint),
                        out _, IntPtr.Zero))
                {
                    return null;
                }
                batteryTag = (uint)Marshal.ReadInt32(outPtr);
            }
            finally
            {
                Marshal.FreeHGlobal(inPtr);
                Marshal.FreeHGlobal(outPtr);
            }

            if (batteryTag == 0)
                return null;

            var info = new BatteryDeviceInfo
            {
                Index = index,
                DevicePath = devicePath
            };

            // BATTERY_INFORMATION
            if (TryQueryStruct<Win32BatteryInterop.BATTERY_INFORMATION>(
                    handle, batteryTag, Win32BatteryInterop.BatteryInformation, out var bi))
            {
                info.Capabilities = bi.Capabilities;
                info.Technology = bi.Technology;
                info.IsSystemBattery = (bi.Capabilities & Win32BatteryInterop.BATTERY_SYSTEM_BATTERY) != 0;
                info.IsRelativeCapacity = (bi.Capabilities & Win32BatteryInterop.BATTERY_CAPACITY_RELATIVE) != 0;
                info.Chemistry = bi.Chemistry != null
                    ? Encoding.ASCII.GetString(bi.Chemistry).Trim('\0', ' ')
                    : "Nieznana";
                info.DesignCapacityMwh = bi.DesignedCapacity;
                info.FullChargedCapacityMwh = bi.FullChargedCapacity;
                info.DefaultAlert1Mwh = bi.DefaultAlert1;
                info.DefaultAlert2Mwh = bi.DefaultAlert2;
                info.CycleCount = bi.CycleCount;
            }

            // BATTERY_STATUS
            var waitStatus = new Win32BatteryInterop.BATTERY_WAIT_STATUS
            {
                BatteryTag = batteryTag,
                Timeout = 0
            };
            int wsSize = Marshal.SizeOf<Win32BatteryInterop.BATTERY_WAIT_STATUS>();
            int bsSize = Marshal.SizeOf<Win32BatteryInterop.BATTERY_STATUS>();
            IntPtr wsPtr = Marshal.AllocHGlobal(wsSize);
            IntPtr bsPtr = Marshal.AllocHGlobal(bsSize);
            try
            {
                Marshal.StructureToPtr(waitStatus, wsPtr, false);
                if (Win32BatteryInterop.DeviceIoControl(
                        handle,
                        Win32BatteryInterop.IOCTL_BATTERY_QUERY_STATUS,
                        wsPtr, (uint)wsSize,
                        bsPtr, (uint)bsSize,
                        out _, IntPtr.Zero))
                {
                    var bs = Marshal.PtrToStructure<Win32BatteryInterop.BATTERY_STATUS>(bsPtr);
                    info.PowerStateFlags = bs.PowerState;
                    info.RemainingCapacityMwh = bs.Capacity;
                    info.VoltageMv = bs.Voltage == 0xFFFFFFFF ? 0 : bs.Voltage;
                    info.RateMw = bs.Rate == int.MinValue ? 0 : bs.Rate;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(wsPtr);
                Marshal.FreeHGlobal(bsPtr);
            }

            // String properties
            info.DeviceName = QueryBatteryString(handle, batteryTag, Win32BatteryInterop.BatteryDeviceName) ?? $"Bateria #{index + 1}";
            info.Manufacturer = QueryBatteryString(handle, batteryTag, Win32BatteryInterop.BatteryManufactureName) ?? "Nieznany";
            info.SerialNumber = QueryBatteryString(handle, batteryTag, Win32BatteryInterop.BatterySerialNumber) ?? "Nieznany";
            info.UniqueId = QueryBatteryString(handle, batteryTag, Win32BatteryInterop.BatteryUniqueID) ?? string.Empty;

            // Temperature (tenths of Kelvin)
            if (TryQueryUInt(handle, batteryTag, Win32BatteryInterop.BatteryTemperature, out uint tempTenthsK) && tempTenthsK > 0)
            {
                double celsius = tempTenthsK / 10.0 - 273.15;
                if (celsius is > -20 and < 120)
                    info.TemperatureC = celsius;
            }

            // Estimated time (seconds)
            if (TryQueryUInt(handle, batteryTag, Win32BatteryInterop.BatteryEstimatedTime, out uint estSec))
                info.EstimatedTimeSeconds = estSec;

            // Manufacture date
            if (TryQueryStruct<Win32BatteryInterop.BATTERY_MANUFACTURE_DATE>(
                    handle, batteryTag, Win32BatteryInterop.BatteryManufactureDate, out var mfg))
            {
                if (mfg.Year >= 1990 && mfg.Year <= DateTime.Now.Year + 1 &&
                    mfg.Month >= 1 && mfg.Month <= 12 &&
                    mfg.Day >= 1 && mfg.Day <= 31)
                {
                    try
                    {
                        info.ManufactureDate = new DateTime(mfg.Year, mfg.Month, mfg.Day);
                    }
                    catch { /* ignore invalid date */ }
                }
            }

            return info;
        }
        finally
        {
            Win32BatteryInterop.CloseHandle(handle);
        }
    }

    private static bool TryQueryStruct<T>(IntPtr handle, uint tag, int level, out T result) where T : struct
    {
        result = default;
        var bqi = new Win32BatteryInterop.BATTERY_QUERY_INFORMATION
        {
            BatteryTag = tag,
            InformationLevel = level,
            AtRate = 0
        };

        int inSize = Marshal.SizeOf<Win32BatteryInterop.BATTERY_QUERY_INFORMATION>();
        int outSize = Marshal.SizeOf<T>();
        IntPtr inPtr = Marshal.AllocHGlobal(inSize);
        IntPtr outPtr = Marshal.AllocHGlobal(outSize);
        try
        {
            Marshal.StructureToPtr(bqi, inPtr, false);
            if (!Win32BatteryInterop.DeviceIoControl(
                    handle,
                    Win32BatteryInterop.IOCTL_BATTERY_QUERY_INFORMATION,
                    inPtr, (uint)inSize,
                    outPtr, (uint)outSize,
                    out _, IntPtr.Zero))
            {
                return false;
            }
            result = Marshal.PtrToStructure<T>(outPtr);
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(inPtr);
            Marshal.FreeHGlobal(outPtr);
        }
    }

    private static bool TryQueryUInt(IntPtr handle, uint tag, int level, out uint value)
    {
        value = 0;
        var bqi = new Win32BatteryInterop.BATTERY_QUERY_INFORMATION
        {
            BatteryTag = tag,
            InformationLevel = level,
            AtRate = 0
        };

        int inSize = Marshal.SizeOf<Win32BatteryInterop.BATTERY_QUERY_INFORMATION>();
        IntPtr inPtr = Marshal.AllocHGlobal(inSize);
        IntPtr outPtr = Marshal.AllocHGlobal(sizeof(uint));
        try
        {
            Marshal.StructureToPtr(bqi, inPtr, false);
            if (!Win32BatteryInterop.DeviceIoControl(
                    handle,
                    Win32BatteryInterop.IOCTL_BATTERY_QUERY_INFORMATION,
                    inPtr, (uint)inSize,
                    outPtr, sizeof(uint),
                    out _, IntPtr.Zero))
            {
                return false;
            }
            value = (uint)Marshal.ReadInt32(outPtr);
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(inPtr);
            Marshal.FreeHGlobal(outPtr);
        }
    }

    private static string? QueryBatteryString(IntPtr handle, uint tag, int level)
    {
        var bqi = new Win32BatteryInterop.BATTERY_QUERY_INFORMATION
        {
            BatteryTag = tag,
            InformationLevel = level,
            AtRate = 0
        };

        int inSize = Marshal.SizeOf<Win32BatteryInterop.BATTERY_QUERY_INFORMATION>();
        const int outSize = 512;
        IntPtr inPtr = Marshal.AllocHGlobal(inSize);
        IntPtr outPtr = Marshal.AllocHGlobal(outSize);
        try
        {
            Marshal.StructureToPtr(bqi, inPtr, false);
            if (!Win32BatteryInterop.DeviceIoControl(
                    handle,
                    Win32BatteryInterop.IOCTL_BATTERY_QUERY_INFORMATION,
                    inPtr, (uint)inSize,
                    outPtr, outSize,
                    out uint bytesReturned, IntPtr.Zero) || bytesReturned == 0)
            {
                return null;
            }
            string? text = Marshal.PtrToStringUni(outPtr)?.Trim('\0', ' ');
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        finally
        {
            Marshal.FreeHGlobal(inPtr);
            Marshal.FreeHGlobal(outPtr);
        }
    }

    private static void LoadPowerSchemes(SystemPowerSummary summary)
    {
        Guid activeGuid = Guid.Empty;
        try
        {
            if (Win32BatteryInterop.PowerGetActiveScheme(IntPtr.Zero, out IntPtr activePtr) == 0 && activePtr != IntPtr.Zero)
            {
                try
                {
                    activeGuid = Marshal.PtrToStructure<Guid>(activePtr);
                }
                finally
                {
                    Win32BatteryInterop.LocalFree(activePtr);
                }
            }

            if (activeGuid != Guid.Empty)
                summary.ActivePowerSchemeName = ReadPowerSchemeFriendlyName(activeGuid) ?? activeGuid.ToString();

            uint index = 0;
            while (index < 64)
            {
                Guid schemeGuid = Guid.Empty;
                uint bufferSize = (uint)Marshal.SizeOf<Guid>();
                uint status = Win32BatteryInterop.PowerEnumerate(
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    Win32BatteryInterop.ACCESS_SCHEME,
                    index, ref schemeGuid, ref bufferSize);

                if (status != 0)
                    break;

                string name = ReadPowerSchemeFriendlyName(schemeGuid) ?? schemeGuid.ToString();
                summary.PowerSchemes.Add(new PowerSchemeInfo
                {
                    Id = schemeGuid,
                    Name = name,
                    IsActive = schemeGuid == activeGuid
                });
                index++;
            }
        }
        catch
        {
            if (string.IsNullOrWhiteSpace(summary.ActivePowerSchemeName))
                summary.ActivePowerSchemeName = "Nieznany";
        }
    }

    private static string? ReadPowerSchemeFriendlyName(Guid schemeGuid)
    {
        uint size = 0;
        Win32BatteryInterop.PowerReadFriendlyName(IntPtr.Zero, ref schemeGuid, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size);
        if (size == 0 || size > 4096)
            return null;

        IntPtr buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (Win32BatteryInterop.PowerReadFriendlyName(IntPtr.Zero, ref schemeGuid, IntPtr.Zero, IntPtr.Zero, buf, ref size) != 0)
                return null;
            return Marshal.PtrToStringUni(buf)?.Trim('\0', ' ');
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    private static void LoadCpuPowerInfo(SystemPowerSummary summary)
    {
        try
        {
            int count = Math.Max(1, Environment.ProcessorCount);
            int structSize = Marshal.SizeOf<Win32BatteryInterop.PROCESSOR_POWER_INFORMATION>();
            uint totalSize = (uint)(count * structSize);
            IntPtr buf = Marshal.AllocHGlobal((int)totalSize);
            try
            {
                if (Win32BatteryInterop.CallNtPowerInformation(
                        Win32BatteryInterop.ProcessorInformation,
                        IntPtr.Zero, 0,
                        buf, totalSize) == 0)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var info = Marshal.PtrToStructure<Win32BatteryInterop.PROCESSOR_POWER_INFORMATION>(
                            IntPtr.Add(buf, i * structSize));
                        summary.CpuPowerInfos.Add(new CpuPowerInfo
                        {
                            Number = info.Number,
                            MaxMhz = info.MaxMhz,
                            CurrentMhz = info.CurrentMhz,
                            MhzLimit = info.MhzLimit,
                            MaxIdleState = info.MaxIdleState,
                            CurrentIdleState = info.CurrentIdleState
                        });
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch
        {
            // Optional diagnostic telemetry
        }
    }
}
