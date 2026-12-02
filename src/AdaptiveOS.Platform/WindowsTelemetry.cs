// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using AdaptiveOS.Core;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace AdaptiveOS.Platform;

public static class WindowsTelemetry
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        internal uint Length, Load;
        internal ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile;
        internal ulong TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        internal byte LineStatus, BatteryFlags, Charge, SystemStatus;
        internal uint SecondsLeft, FullLifetime;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    public static extern ushort GetActiveProcessorGroupCount();
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out PowerStatus power);
    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerGetActiveScheme(nint reserved, out nint scheme);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint LocalFree(nint memory);

    public static CpuTimes ReadCpu()
    {
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "GetSystemTimes failed.");
        return new(idle, kernel, user);
    }

    public static (ulong Total, ulong Available) ReadMemory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "GlobalMemoryStatusEx failed.");
        return (status.TotalPhysical, status.AvailablePhysical);
    }

    public static (string Source, int? Percent) ReadPower()
    {
        if (!GetSystemPowerStatus(out var power))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "GetSystemPowerStatus failed.");
        return PowerSource.Decode(power.LineStatus, power.BatteryFlags, power.Charge);
    }

    public static Guid ReadPlan()
    {
        uint code = PowerGetActiveScheme(0, out nint scheme);
        if (code != 0)
            throw new Win32Exception((int)code, "PowerGetActiveScheme failed.");
        try { return Marshal.PtrToStructure<Guid>(scheme); }
        finally { LocalFree(scheme); }
    }
}
