// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using AdaptiveOS.Core;
using Microsoft.Win32.SafeHandles;

namespace AdaptiveOS.Platform;

/// <summary>CPU budget for cooperative workers whose lifetime belongs to their controller.</summary>
public sealed class WorkerCpuJob : IJournalActuator, IDisposable
{
    public const string Module = "worker-job-cpu";
    public JournalTarget Target { get; } = new(Module, Guid.NewGuid().ToString("D"));
    private readonly SafeFileHandle job;

    [StructLayout(LayoutKind.Sequential)]
    private struct CpuRate { internal uint Flags, Rate; }

    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION begins with JOBOBJECT_BASIC_LIMIT_INFORMATION.
    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        internal long ProcessTime, JobTime;
        internal uint Flags;
        internal nuint MinimumWorkingSet, MaximumWorkingSet;
        internal uint ActiveProcesses;
        internal nuint Affinity;
        internal uint Priority, Scheduling;
        // BASIC_LIMIT_INFORMATION ends on an eight-byte boundary, including on x86.
        internal ulong Reads, Writes, Other, ReadBytes, WrittenBytes, OtherBytes;
        internal nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObjectW(nint attributes, nint name);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool IsProcessInJob(SafeProcessHandle process, SafeFileHandle job, out bool member);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int info, in Limits limits, int size);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int info, in CpuRate rate, int size);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool QueryInformationJobObject(SafeFileHandle job, int info, out CpuRate rate, int size, out uint used);

    public WorkerCpuJob()
    {
        job = CreateJobObjectW(0, 0);
        if (job.IsInvalid) throw new Win32Exception(Marshal.GetLastPInvokeError());
        var limits = new Limits { Flags = 0x2000 }; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if (!SetInformationJobObject(job, 9, limits, Marshal.SizeOf<Limits>()))
        {
            int error = Marshal.GetLastPInvokeError();
            job.Dispose();
            throw new Win32Exception(error);
        }
    }

    // A trusted child waits for the controller before doing work or starting descendants.
    public void AttachWorker(SafeProcessHandle worker)
    {
        if (!AssignProcessToJobObject(job, worker)) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public ProcessSettingsActuator SettingsForWorker(SafeProcessHandle worker)
    {
        if (!IsProcessInJob(worker, job, out bool member)) throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (!member) throw new InvalidOperationException("Process is outside this worker job.");
        return new ProcessSettingsActuator(worker, ownedWorker: true);
    }

    public string Read(JournalTarget target)
    {
        if (target != Target) throw new InvalidDataException("Worker job mismatch.");
        if (!QueryInformationJobObject(job, 15, out var rate, 8, out uint used))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (used != 8) throw new InvalidDataException("Invalid job CPU rate length.");
        return rate.Flags switch
        {
            0 => "off",
            5 when rate.Rate is >= 1 and <= 10000 => rate.Rate.ToString(CultureInfo.InvariantCulture),
            _ => throw new InvalidDataException("Unexpected job CPU policy.")
        };
    }

    public void Write(JournalTarget target, string value)
    {
        if (target != Target) throw new InvalidDataException("Worker job mismatch.");
        CpuRate policy = default;
        if (value != "off")
        {
            if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint rate) ||
                rate is 0 or > 10000 || value != rate.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException("Expected a CPU rate in hundredths of a percent.");
            policy = new CpuRate { Flags = 5, Rate = rate };
        }
        if (!SetInformationJobObject(job, 15, policy, 8)) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Dispose() => job.Dispose();
}
