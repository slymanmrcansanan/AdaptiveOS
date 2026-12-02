// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace AdaptiveOS;

internal readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User)
{
    internal double? BusyPercent(CpuTimes next)
    {
        if (next.Idle < Idle || next.Kernel < Kernel || next.User < User)
            return null;
        ulong idle = next.Idle - Idle;
        ulong kernel = next.Kernel - Kernel;
        double total = (double)kernel + (next.User - User);
        if (total == 0 || idle > kernel)
            return null;
        return Math.Round(100 * (total - idle) / total, 2);
    }
}

internal static class WindowsTelemetry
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
    internal static extern ushort GetActiveProcessorGroupCount();
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out PowerStatus power);
    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerGetActiveScheme(nint reserved, out nint scheme);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint LocalFree(nint memory);

    internal static CpuTimes ReadCpu()
    {
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "GetSystemTimes failed.");
        return new(idle, kernel, user);
    }

    internal static (ulong Total, ulong Available) ReadMemory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "GlobalMemoryStatusEx failed.");
        return (status.TotalPhysical, status.AvailablePhysical);
    }

    internal static (string Source, int? Percent) DecodePower(byte line, byte flags, byte charge)
    {
        string source = line switch { 0 => "offline", 1 => "online", _ => "unknown" };
        return (source, flags != 128 && charge <= 100 ? charge : null);
    }

    internal static (string Source, int? Percent) ReadPower()
    {
        if (!GetSystemPowerStatus(out var power))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "GetSystemPowerStatus failed.");
        return DecodePower(power.LineStatus, power.BatteryFlags, power.Charge);
    }

    internal static Guid ReadPlan()
    {
        uint code = PowerGetActiveScheme(0, out nint scheme);
        if (code != 0)
            throw new Win32Exception((int)code, "PowerGetActiveScheme failed.");
        try { return Marshal.PtrToStructure<Guid>(scheme); }
        finally { LocalFree(scheme); }
    }
}
