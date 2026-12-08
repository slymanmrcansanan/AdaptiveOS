// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Runtime.InteropServices;
using AdaptiveOS.Core;

namespace AdaptiveOS.Platform;

public static class WindowsProcessSensor
{
    private const int SystemProcessInformation = 5;
    private const int InfoLengthMismatch = unchecked((int)0xC0000004);
    private const int MaxBufferBytes = 64 * 1024 * 1024;

    // Fixed prefix of SYSTEM_PROCESS_INFORMATION. Native-sized fields preserve ABI alignment.
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessHeader
    {
        internal uint NextOffset, ThreadCount;
        internal long PrivateWorkingSet;
        internal uint HardFaults, PeakThreadCount;
        internal ulong Cycles;
        internal long Created, UserTicks, KernelTicks;
        internal ushort NameBytes, NameCapacity;
        internal nint Name;
        internal int BasePriority;
        internal nint Pid, ParentPid;
        internal uint Handles, SessionId;
        internal nuint ProcessKey, PeakVirtual, Virtual;
        internal uint PageFaults;
        internal nuint PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonPagedPool, NonPagedPool;
        internal nuint PageFile, PeakPageFile, PrivatePages;
        internal long ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtQuerySystemInformation(int informationClass, nint buffer, int size, out uint used);

    public static ProcessActivitySample Sample(CancellationToken stop) => Measure(1, 1000, stop).Single();

    public static IEnumerable<ProcessActivitySample> Watch(int? count, CancellationToken stop) => Measure(count, 5000, stop);

    // The always-on history uses a slower cadence than an explicitly requested diagnostic trace.
    public static IEnumerable<ProcessActivitySample> WatchHistory(int? count, CancellationToken stop,
        Action<ProcessActivitySample, IReadOnlyList<ProcessReading>, double?>? onWindow = null) =>
        Measure(count, 15000, stop, onWindow);

    private static IEnumerable<ProcessActivitySample> Measure(int? count, int intervalMs, CancellationToken stop,
        Action<ProcessActivitySample, IReadOnlyList<ProcessReading>, double?>? onWindow = null)
    {
        if (count is <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        stop.ThrowIfCancellationRequested();
        using var reader = new SnapshotReader();
        var before = reader.Read();
        bool measureCpu = onWindow != null && WindowsTelemetry.GetActiveProcessorGroupCount() == 1;
        CpuTimes previousCpu = measureCpu ? WindowsTelemetry.ReadCpu() : default;
        for (long index = 0; count == null || index < count; index++)
        {
            if (stop.WaitHandle.WaitOne(intervalMs)) stop.ThrowIfCancellationRequested();
            var after = reader.Read();
            var currentCpu = measureCpu ? WindowsTelemetry.ReadCpu() : default;
            var sample = ProcessActivitySample.Compare(before.Processes, after.Processes, after.Utc,
                Stopwatch.GetElapsedTime(before.Timestamp, after.Timestamp));
            onWindow?.Invoke(sample, after.Processes, measureCpu ? previousCpu.BusyPercent(currentCpu) : null);
            previousCpu = currentCpu;
            yield return sample;
            before = after;
        }
    }

    public static (long Timestamp, DateTimeOffset Utc, IReadOnlyList<ProcessReading> Processes) ReadSnapshot()
    {
        using var reader = new SnapshotReader();
        return reader.Read();
    }

    private sealed class SnapshotReader : IDisposable
    {
        private int capacity = 1024 * 1024;
        private nint buffer = Marshal.AllocHGlobal(1024 * 1024);

        internal (long Timestamp, DateTimeOffset Utc, IReadOnlyList<ProcessReading> Processes) Read()
        {
            while (true)
            {
                int status = NtQuerySystemInformation(SystemProcessInformation, buffer, capacity, out uint used);
                if (status == 0)
                {
                    long timestamp = Stopwatch.GetTimestamp();
                    var utc = DateTimeOffset.UtcNow;
                    if (used > capacity) throw new InvalidDataException("Invalid process snapshot length.");
                    return (timestamp, utc, Parse(buffer, (int)used));
                }
                if (status != InfoLengthMismatch)
                    throw new IOException($"NtQuerySystemInformation failed (NTSTATUS 0x{status:X8}).");
                if (capacity == MaxBufferBytes || used > MaxBufferBytes)
                    throw new IOException("Process snapshot exceeds the 64 MiB limit.");
                capacity = Math.Min(MaxBufferBytes, Math.Max(capacity * 2, (int)used));
                buffer = Marshal.ReAllocHGlobal(buffer, capacity);
            }
        }

        public void Dispose() => Marshal.FreeHGlobal(buffer);
    }

    private static List<ProcessReading> Parse(nint buffer, int used)
    {
        int headerBytes = Marshal.SizeOf<ProcessHeader>();
        var rows = new List<ProcessReading>();
        for (int offset = 0; used - offset >= headerBytes;)
        {
            nint address = buffer + offset;
            var p = Marshal.PtrToStructure<ProcessHeader>(address);
            int remaining = used - offset;
            if (p.NextOffset != 0 && (p.NextOffset < headerBytes || p.NextOffset > remaining - headerBytes))
                throw new InvalidDataException("Invalid next process offset.");
            int length = p.NextOffset == 0 ? remaining : (int)p.NextOffset;
            // PID 0 represents idle CPU time. A missing creation time cannot identify a process instance.
            if (p.Pid != 0 && p.Created > 0)
            {
                string? name = null;
                if (p.NameBytes != 0)
                {
                    if ((p.NameBytes & 1) != 0 || p.NameBytes > p.NameCapacity || p.NameBytes > length ||
                        (nuint)(p.Name - address) > (nuint)(length - p.NameBytes))
                        throw new InvalidDataException("Invalid process image name.");
                    name = Marshal.PtrToStringUni(p.Name, p.NameBytes / sizeof(char));
                }
                rows.Add(new(checked((int)p.Pid), DateTime.FromFileTimeUtc(p.Created),
                    name, checked(p.UserTicks + p.KernelTicks), p.ReadBytes, p.WriteBytes) { SessionId = p.SessionId });
            }
            if (p.NextOffset == 0) return rows;
            offset += length;
        }
        throw new InvalidDataException("Incomplete process snapshot.");
    }
}
