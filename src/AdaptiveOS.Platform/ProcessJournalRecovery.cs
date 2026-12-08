// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using AdaptiveOS.Core;
using Microsoft.Win32.SafeHandles;

namespace AdaptiveOS.Platform;

/// <summary>Resolves previously journaled instances during startup, panic restore and offline uninstall.</summary>
public sealed class ProcessJournalRecovery : IJournalActuator
{
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    internal static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint pid);

    public string? Read(JournalTarget target) => Access(target, null);

    public void Write(JournalTarget target, string value) => Access(target, value);

    private static string? Access(JournalTarget target, string? restore)
    {
        if (target.Kind is not ("process-priority" or "process-memory-priority" or "process-io-priority"
            or "process-eco-qos" or "process-default-cpu-sets" or "process-worker-affinity"))
            throw new InvalidDataException("Unknown journaled process setting.");
        var parts = target.Identity.Split('/');
        if (parts.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) || pid <= 0 ||
            !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long created) || created <= 0 ||
            FormattableString.Invariant($"{pid}/{created}") != target.Identity)
            throw new InvalidDataException("Invalid journaled process identity.");

        bool StillListed() => WindowsProcessSensor.ReadSnapshot().Processes.Any(p =>
            p.Pid == pid && p.StartedUtc.ToFileTime() == created);
        if (!StillListed()) return null;

        const uint query = 0x0400, synchronize = 0x00100000, set = 0x0200;
        using var handle = OpenProcess(query | synchronize | (restore == null ? 0u : set), false, (uint)pid);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            if (!StillListed()) return null;
            throw new Win32Exception(error, $"Cannot reopen journaled process {pid} (Win32 {error}).");
        }

        // Job membership cannot be removed from a living worker. The ACL-protected affinity entry was
        // written for a member. Check creation time again on the very handle used for the operation.
        var actuator = new ProcessSettingsActuator(handle, ownedWorker: target.Kind == "process-worker-affinity");
        if (actuator.PriorityClass.Identity != target.Identity) return null;
        if (restore == null) return actuator.Read(target);
        actuator.Write(target, restore);
        return null;
    }
}
