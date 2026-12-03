// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AdaptiveOS.Platform;

public sealed record ProcessInstance(uint Pid, DateTimeOffset StartedUtc);
public sealed record ProcessTraceItem(string Kind, DateTimeOffset Utc, ProcessInstance? Process,
    IReadOnlyList<ProcessInstance>? Processes, string? Reason);

public static class ProcessEventTrace
{
    private const string SessionName = "AdaptiveOS.ProcessEvents";
    private static readonly Guid Provider = new("22fb2cd6-0e7b-422b-a0c7-2fad1fd0e716");

    [StructLayout(LayoutKind.Sequential)]
    private struct Properties
    {
        internal uint Size, ProviderId;
        internal ulong HistoricalContext, Timestamp;
        internal Guid Guid;
        internal uint Clock, Flags;
        internal uint BufferKB, MinBuffers, MaxBuffers, MaxFile, Mode, FlushSeconds, EnableFlags, AgeLimit;
        internal uint Buffers, FreeBuffers, EventsLost, BuffersWritten, LogBuffersLost, RealTimeBuffersLost;
        internal nint LoggerThread;
        internal uint FileNameOffset, NameOffset;
    }

    // EVENT_HEADER has fixed layout on both 32-bit and 64-bit consumers.
    [StructLayout(LayoutKind.Explicit, Size = 80)]
    private struct Header
    {
        [FieldOffset(16)] internal long Timestamp;
        [FieldOffset(24)] internal Guid Provider;
        [FieldOffset(40)] internal ushort Id;
        [FieldOffset(42)] internal byte Version;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Record
    {
        internal Header Header;
        internal uint BufferContext;
        internal ushort ExtendedCount, Length;
        internal nint ExtendedData, Data, Context;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void RecordCallback(in Record record);

    [StructLayout(LayoutKind.Sequential)]
    private struct Options
    {
        internal uint Modes;
        internal nint EventCallback, EventContext, BufferCallback, BufferContext;
    }

    [DllImport("sechost.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint StartTraceW(out ulong session, string name, nint properties);
    [DllImport("sechost.dll", ExactSpelling = true)]
    private static extern uint ControlTraceW(ulong session, nint name, nint properties, uint code);
    [DllImport("sechost.dll", ExactSpelling = true)]
    private static extern uint EnableTraceEx2(ulong session, in Guid provider, uint control, byte level,
        ulong anyKeyword, ulong allKeywords, uint timeoutMs, nint parameters);
    [DllImport("sechost.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ulong OpenTraceFromRealTimeLogger(string name, in Options options, nint header);
    [DllImport("sechost.dll", ExactSpelling = true)]
    private static extern uint ProcessTrace(in ulong trace, uint count, nint startTime, nint endTime);
    [DllImport("sechost.dll", ExactSpelling = true)]
    private static extern uint CloseTrace(ulong trace);

    private static void Check(uint code, string operation)
    {
        if (code != 0) throw new Win32Exception((int)code, $"{operation}: {new Win32Exception((int)code).Message}");
    }

    public static void Run(TimeSpan? duration, CancellationToken stop, Action<ProcessTraceItem> sink)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
            throw new IOException("process-events requires Windows 11 22H2 or later.");
        stop.ThrowIfCancellationRequested();
        int headerSize = Marshal.SizeOf<Properties>();
        int capacity = headerSize + 4096;
        nint memory = Marshal.AllocHGlobal(capacity);
        try
        {
            Marshal.Copy(new byte[capacity], 0, memory, capacity);
            Marshal.StructureToPtr(new Properties { Size = (uint)capacity, Flags = 0x20000, Clock = 1,
                NameOffset = (uint)headerSize, Mode = 0x100, FlushSeconds = 1, BufferKB = 32 }, memory, false);
            Check(StartTraceW(out ulong session, SessionName, memory), "StartTraceW");
            try { Consume(session, memory, duration, stop, sink); }
            finally
            {
                uint result = ControlTraceW(session, 0, memory, 1);
                if (result != 4201) Check(result, "Stop ETW session");
            }
        }
        finally { Marshal.FreeHGlobal(memory); }
    }

    private static void Consume(ulong session, nint properties, TimeSpan? duration, CancellationToken stop,
        Action<ProcessTraceItem> sink)
    {
        using var queue = new BlockingCollection<ProcessTraceItem>(1024);
        long missed = 0;
        void Receive(in Record r)
        {
            if (r.Header.Provider != Provider || r.Header.Id is not (1 or 2)) return;
            try
            {
                int createdOffset = CreationOffset(r.Header.Id, r.Header.Version);
                if (createdOffset < 0 || r.Data == 0 || r.Length < createdOffset + sizeof(long))
                {
                    Interlocked.Increment(ref missed);
                    return;
                }
                uint pid = unchecked((uint)Marshal.ReadInt32(r.Data));
                long created = Marshal.ReadInt64(r.Data, createdOffset);
                var identity = new ProcessInstance(pid, DateTime.FromFileTimeUtc(created));
                if (!queue.TryAdd(new(r.Header.Id == 1 ? "start" : "stop",
                    DateTime.FromFileTimeUtc(r.Header.Timestamp), identity, null, null)))
                    Interlocked.Increment(ref missed);
            }
            catch (ArgumentOutOfRangeException) { Interlocked.Increment(ref missed); }
        }

        RecordCallback callback = Receive;
        var options = new Options { EventCallback = Marshal.GetFunctionPointerForDelegate(callback) };
        ulong trace = OpenTraceFromRealTimeLogger(SessionName, options, 0);
        if (trace == ulong.MaxValue) throw new Win32Exception(Marshal.GetLastPInvokeError(), "OpenTraceFromRealTimeLogger failed.");
        Task<uint>? pump = null;
        try
        {
            pump = Task.Factory.StartNew(() => ProcessTrace(trace, 1, 0, 0), CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Check(EnableTraceEx2(session, Provider, 1, 5, 0x10, 0, 5000, 0), "Enable process provider");
            var delivery = new Delivery(sink);
            var timer = Stopwatch.StartNew();
            var nextCheck = TimeSpan.FromSeconds(2);
            void CheckLoss()
            {
                Check(ControlTraceW(session, 0, properties, 0), "Query ETW loss counters");
                var p = Marshal.PtrToStructure<Properties>(properties);
                delivery.CheckLoss(p.EventsLost, p.RealTimeBuffersLost, Interlocked.Read(ref missed));
            }
            while (true)
            {
                stop.ThrowIfCancellationRequested();
                if (pump.IsCompleted)
                {
                    Check(pump.GetAwaiter().GetResult(), "ProcessTrace");
                    throw new IOException("ETW session ended unexpectedly.");
                }
                var elapsed = timer.Elapsed;
                if (duration.HasValue && elapsed >= duration.Value)
                {
                    CheckLoss();
                    break;
                }
                if (elapsed >= nextCheck)
                {
                    CheckLoss();
                    nextCheck = elapsed + TimeSpan.FromSeconds(2);
                }
                var until = duration.HasValue && duration.Value < nextCheck ? duration.Value : nextCheck;
                int waitMs = (int)Math.Ceiling((until - elapsed).TotalMilliseconds);
                if (queue.TryTake(out var item, waitMs, stop)) delivery.Publish(item);
            }
        }
        finally
        {
            CloseTrace(trace);
            pump?.GetAwaiter().GetResult();
            GC.KeepAlive(callback);
        }
    }

    internal static int CreationOffset(ushort eventId, byte version) => (eventId, version) switch
    {
        (1, <= 2) or (2, <= 1) => 4,
        (1, 3 or 4) or (2, 2) => 12,
        _ => -1
    };

    internal sealed class Delivery
    {
        private readonly Action<ProcessTraceItem> sink;
        private (uint Events, uint Buffers, long Local) lastLoss;
        private DateTimeOffset cutoff;

        internal Delivery(Action<ProcessTraceItem> sink)
        {
            this.sink = sink;
            Snapshot("initial");
        }

        internal void CheckLoss(uint events, uint buffers, long local)
        {
            if (lastLoss == (events, buffers, local)) return;
            Snapshot("loss");
            lastLoss = (events, buffers, local);
        }

        internal void Publish(ProcessTraceItem item)
        {
            if (item.Utc >= cutoff) sink(item);
        }

        private void Snapshot(string reason)
        {
            // Replay events overlapping the scan. Consumers key insertion and removal by PID + start time.
            cutoff = DateTimeOffset.UtcNow;
            var scan = WindowsProcessSensor.ReadSnapshot();
            var active = scan.Processes.Select(p => new ProcessInstance((uint)p.Pid, p.StartedUtc)).ToArray();
            sink(new("snapshot", scan.Utc, null, active, reason));
        }
    }
}
