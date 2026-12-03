// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using AdaptiveOS.Core;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace AdaptiveOS.Platform;

public sealed record AntiCheatService(string Name, string Family, string? Type, string State, int? Error);
public sealed record AntiCheatReport(DateTimeOffset Utc, IReadOnlyList<AntiCheatService> Services);

public static class AntiCheatInventory
{
    private sealed class ServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public ServiceHandle() : base(true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Status
    {
        internal uint Type, State, Controls, ExitCode, SpecificExitCode, Checkpoint, WaitHint;
    }

    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern ServiceHandle OpenSCManagerW(nint machine, nint database, uint access);
    [DllImport("advapi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenServiceW(ServiceHandle manager, string name, uint access);
    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool QueryServiceStatus(ServiceHandle service, out Status status);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern bool CloseServiceHandle(nint handle);

    public static AntiCheatReport Read()
    {
        using var manager = OpenSCManagerW(0, 0, 1); // SC_MANAGER_CONNECT
        if (manager.IsInvalid) throw new Win32Exception(Marshal.GetLastPInvokeError());
        using var keys = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")
            ?? throw new IOException("Cannot enumerate registered services.");
        var rows = new List<AntiCheatService>();
        foreach (string name in keys.GetSubKeyNames().Order(StringComparer.OrdinalIgnoreCase))
        {
            string? family = AntiCheatCatalog.FamilyForService(name);
            if (family != null) rows.Add(ReadStatus(manager, name, family));
        }
        return new(DateTimeOffset.UtcNow, rows);
    }

    private static AntiCheatService ReadStatus(ServiceHandle manager, string name, string family)
    {
        using var service = OpenServiceW(manager, name, 4); // SERVICE_QUERY_STATUS
        if (service.IsInvalid || !QueryServiceStatus(service, out var status))
            return new(name, family, null, "unknown", Marshal.GetLastPInvokeError());
        string state = status.State switch
        {
            1 => "stopped", 2 => "start-pending", 3 => "stop-pending", 4 => "running",
            5 => "continue-pending", 6 => "pause-pending", 7 => "paused", _ => "unknown"
        };
        return new(name, family, (status.Type & 0x0B) != 0 ? "driver" : "service", state, null);
    }
}
