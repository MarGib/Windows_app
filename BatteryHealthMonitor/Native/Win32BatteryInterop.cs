using System;
using System.Runtime.InteropServices;

namespace BatteryHealthMonitor.Native;

internal static class Win32BatteryInterop
{
    // Device interface GUID for Batteries: {72631e54-78a4-11d0-bcf7-00aa00b7b32a}
    public static readonly Guid GUID_DEVCLASS_BATTERY = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");

    public const uint DIGCF_PRESENT = 0x00000002;
    public const uint DIGCF_DEVICEINTERFACE = 0x00000010;

    public const uint GENERIC_READ = 0x80000000;
    public const uint GENERIC_WRITE = 0x40000000;
    public const uint FILE_SHARE_READ = 0x00000001;
    public const uint FILE_SHARE_WRITE = 0x00000002;
    public const uint OPEN_EXISTING = 3;
    public const uint FILE_ATTRIBUTE_NORMAL = 0x80;

    public static readonly IntPtr INVALID_HANDLE_VALUE = new(-1);

    // Battery IOCTLs
    public const uint IOCTL_BATTERY_QUERY_TAG = 0x00294040;
    public const uint IOCTL_BATTERY_QUERY_INFORMATION = 0x00294044;
    public const uint IOCTL_BATTERY_QUERY_STATUS = 0x0029404C;

    // BATTERY_QUERY_INFORMATION_LEVEL
    public const int BatteryInformation = 0;
    public const int BatteryGranularityInformation = 1;
    public const int BatteryTemperature = 2;
    public const int BatteryEstimatedTime = 3;
    public const int BatteryDeviceName = 4;
    public const int BatteryManufactureDate = 5;
    public const int BatteryManufactureName = 6;
    public const int BatteryUniqueID = 7;
    public const int BatterySerialNumber = 8;

    // BATTERY_INFORMATION Capabilities flags
    public const uint BATTERY_SYSTEM_BATTERY = 0x80000000;
    public const uint BATTERY_CAPACITY_RELATIVE = 0x40000000;

    // Power Information Levels (CallNtPowerInformation)
    public const int ProcessorInformation = 11;

    // Power Enumerate access flags
    public const uint ACCESS_SCHEME = 16;

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BATTERY_QUERY_INFORMATION
    {
        public uint BatteryTag;
        public int InformationLevel;
        public int AtRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BATTERY_INFORMATION
    {
        public uint Capabilities;
        public byte Technology;
        public byte Reserved0;
        public byte Reserved1;
        public byte Reserved2;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public byte[] Chemistry;
        public uint DesignedCapacity;
        public uint FullChargedCapacity;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
        public uint CriticalBias;
        public uint CycleCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BATTERY_WAIT_STATUS
    {
        public uint BatteryTag;
        public uint Timeout;
        public uint PowerState;
        public uint LowCapacity;
        public uint HighCapacity;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BATTERY_STATUS
    {
        public uint PowerState;
        public uint Capacity;
        public uint Voltage;
        public int Rate;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BATTERY_MANUFACTURE_DATE
    {
        public byte Day;
        public byte Month;
        public ushort Year;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BATTERY_REPORTING_SCALE
    {
        public uint Granularity;
        public uint Capacity;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_CAPABILITIES
    {
        [MarshalAs(UnmanagedType.I1)] public bool PowerButtonPresent;
        [MarshalAs(UnmanagedType.I1)] public bool SleepButtonPresent;
        [MarshalAs(UnmanagedType.I1)] public bool LidPresent;
        [MarshalAs(UnmanagedType.I1)] public bool SystemS1;
        [MarshalAs(UnmanagedType.I1)] public bool SystemS2;
        [MarshalAs(UnmanagedType.I1)] public bool SystemS3;
        [MarshalAs(UnmanagedType.I1)] public bool SystemS4;
        [MarshalAs(UnmanagedType.I1)] public bool SystemS5;
        [MarshalAs(UnmanagedType.I1)] public bool HiberFilePresent;
        [MarshalAs(UnmanagedType.I1)] public bool FullWake;
        [MarshalAs(UnmanagedType.I1)] public bool VideoDimPresent;
        [MarshalAs(UnmanagedType.I1)] public bool ApmPresent;
        [MarshalAs(UnmanagedType.I1)] public bool UpsPresent;
        [MarshalAs(UnmanagedType.I1)] public bool ThermalControl;
        [MarshalAs(UnmanagedType.I1)] public bool ProcessorThrottle;
        public byte ProcessorMinThrottle;
        public byte ProcessorMaxThrottle;
        [MarshalAs(UnmanagedType.I1)] public bool FastSystemS4;
        [MarshalAs(UnmanagedType.I1)] public bool Hiberboot;
        [MarshalAs(UnmanagedType.I1)] public bool WakeAlarmPresent;
        [MarshalAs(UnmanagedType.I1)] public bool AoAc;
        [MarshalAs(UnmanagedType.I1)] public bool DiskSpinDown;
        public byte HiberFileType;
        [MarshalAs(UnmanagedType.I1)] public bool AoAcConnectivitySupported;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] Spare3;
        [MarshalAs(UnmanagedType.I1)] public bool SystemBatteriesPresent;
        [MarshalAs(UnmanagedType.I1)] public bool BatteriesAreShortTerm;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)]
        public BATTERY_REPORTING_SCALE[] BatteryScale;
        public int AcOnLineWake;
        public int SoftLidWake;
        public int RtcWake;
        public int MinDeviceWakeState;
        public int DefaultLowLatencyWake;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESSOR_POWER_INFORMATION
    {
        public uint Number;
        public uint MaxMhz;
        public uint CurrentMhz;
        public uint MhzLimit;
        public uint MaxIdleState;
        public uint CurrentIdleState;
    }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr SetupDiGetClassDevs(
        ref Guid ClassGuid,
        IntPtr Enumerator,
        IntPtr hwndParent,
        uint Flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr DeviceInfoSet,
        IntPtr DeviceInfoData,
        ref Guid InterfaceClassGuid,
        uint MemberIndex,
        ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr DeviceInfoSet,
        ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,
        IntPtr DeviceInterfaceDetailData,
        uint DeviceInterfaceDetailDataSize,
        out uint RequiredSize,
        IntPtr DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeviceIoControl(
        IntPtr hDevice,
        uint dwIoControlCode,
        IntPtr lpInBuffer,
        uint nInBufferSize,
        IntPtr lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("kernel32.dll")]
    public static extern IntPtr LocalFree(IntPtr hMem);

    [DllImport("powrprof.dll")]
    public static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

    [DllImport("powrprof.dll")]
    public static extern uint PowerReadFriendlyName(
        IntPtr RootPowerKey,
        ref Guid SchemeGuid,
        IntPtr SubGroupOfPowerSettingsGuid,
        IntPtr PowerSettingGuid,
        IntPtr Buffer,
        ref uint BufferSize);

    [DllImport("powrprof.dll")]
    public static extern uint PowerEnumerate(
        IntPtr RootPowerKey,
        IntPtr SchemeGuid,
        IntPtr SubGroupOfPowerSettingsGuid,
        uint AccessFlags,
        uint Index,
        ref Guid Buffer,
        ref uint BufferSize);

    [DllImport("powrprof.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetPwrCapabilities(out SYSTEM_POWER_CAPABILITIES lpspc);

    [DllImport("powrprof.dll")]
    public static extern uint CallNtPowerInformation(
        int InformationLevel,
        IntPtr InputBuffer,
        uint InputBufferLength,
        IntPtr OutputBuffer,
        uint OutputBufferLength);
}
