// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using AdaptiveOS.Core;
using Microsoft.Win32.SafeHandles;

namespace AdaptiveOS.Platform;

public static class BuildWorkerPriority
{
    // SYSTEM_PROCESS_ID_INFORMATION carries the caller's UNICODE_STRING buffer.
    [StructLayout(LayoutKind.Sequential)]
    private struct ImageByPid
    {
        internal nint Pid;
        internal ushort Length, Capacity;
        internal nint Buffer;
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtQuerySystemInformation(int informationClass, ref ImageByPid image, int size, out uint used);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint QueryDosDeviceW(string drive, StringBuilder path, int capacity);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int chars);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GetProcessInformation(SafeProcessHandle process, int info, out uint protection, uint size);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool IsProcessCritical(SafeProcessHandle process, out bool critical);

    // Called only for an identity selected again from the requesting session's current preview.
    public static ServiceResponse Lower(ChangeJournal journal, WorkerInstance worker, bool automatic = false)
    {
        string? native = ReadImageByPid(worker.Pid);
        if (native == null || !IsInstalledBuildImage(native)) return new("worker-image-unverified");

        const uint queryLimited = 0x1000;
        using var process = ProcessJournalRecovery.OpenProcess(queryLimited, false, (uint)worker.Pid);
        if (process.IsInvalid) return new("worker-unavailable");
        try
        {
            var actuator = new ProcessSettingsActuator(process);
            var target = actuator.PriorityClass;
            if (target.Identity != FormattableString.Invariant($"{worker.Pid}/{worker.CreatedFileTime}"))
                return new("worker-unavailable");
            var confirmed = new StringBuilder(1024);
            int chars = confirmed.Capacity;
            if (!QueryFullProcessImageNameW(process, 1, confirmed, ref chars) ||
                !string.Equals(native, confirmed.ToString(), StringComparison.OrdinalIgnoreCase))
                return new("worker-image-unverified");
            const int processProtectionLevelInfo = 7;
            const uint protectionLevelNone = 0xfffffffe;
            if (!IsProcessCritical(process, out bool critical) || critical ||
                !GetProcessInformation(process, processProtectionLevelInfo, out uint level, sizeof(uint)) || level != protectionLevelNone)
                return new("worker-protection-unverified");

            // Keep the process object pinned while the journal reopens and checks this exact instance.
            string owner = automatic ? BuildThrottlePolicy.Owner : "background-build";
            var entry = journal.Apply(ProcessSettingsActuator.Module, target, "BelowNormal", owner,
                expectedOriginal: "Normal");
            return entry is null || entry.State == JournalState.Applied
                ? new(null, WorkerPriority: new("BelowNormal", entry?.Id)) : new("priority-not-applied");
        }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidDataException or
            UnauthorizedAccessException or InvalidOperationException)
        {
            return new("priority-not-applied");
        }
    }

    private static string? ReadImageByPid(int pid)
    {
        const ushort capacity = 2048;
        nint buffer = Marshal.AllocHGlobal(capacity);
        try
        {
            var image = new ImageByPid { Pid = pid, Capacity = capacity, Buffer = buffer };
            const int systemProcessIdInformation = 88;
            int status = NtQuerySystemInformation(systemProcessIdInformation, ref image, Marshal.SizeOf<ImageByPid>(), out _);
            return status == 0 && image.Buffer == buffer && image.Length is > 0 and <= capacity && image.Length % 2 == 0
                ? Marshal.PtrToStringUni(buffer, image.Length / sizeof(char)) : null;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static bool IsInstalledBuildImage(string image)
    {
        static string? RelativeTo(string image, Environment.SpecialFolder folder)
        {
            string directory = Environment.GetFolderPath(folder);
            if (directory.Length < 3 || directory[1] != ':') return null;
            var device = new StringBuilder(1024);
            if (QueryDosDeviceW(directory[..2], device, device.Capacity) == 0) return null;
            string prefix = device.ToString() + directory[2..] + @"\";
            return image.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? image[prefix.Length..] : null;
        }

        var framework = RelativeTo(image, Environment.SpecialFolder.Windows)?.ToLowerInvariant().Split('\\');
        if (framework is ["microsoft.net", "framework" or "framework64", "v4.0.30319", "msbuild.exe" or "csc.exe" or "vbc.exe"])
            return true;

        var sdk = RelativeTo(image, Environment.SpecialFolder.ProgramFiles)?.ToLowerInvariant().Split('\\');
        return sdk is ["dotnet", "sdk", var version, ..] && Version.TryParse(version, out _) &&
            (sdk is [_, _, _, "msbuild.exe"] or [_, _, _, "roslyn", "bincore", "vbcscompiler.exe" or "csc.exe" or "vbc.exe"]);
    }
}
