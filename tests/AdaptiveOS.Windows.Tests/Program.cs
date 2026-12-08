// SPDX-License-Identifier: GPL-3.0-or-later
using AdaptiveOS.Core;
using AdaptiveOS.Platform;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("AdaptiveOS.Windows.Tests runs only on Windows.");
    return 2;
}

// Live sensor checks and a reversible priority trial limited to this test process.
var t = new TestRunner();
if (args is ["--recover-test-journal", var journalPath]) return ProcessRecoveryTests.Recover(journalPath);
if (args is ["--cpu-job-worker"]) return WorkerCpuJobTests.Worker();
if (args is ["--job-cpu"])
{
    WorkerCpuJobTests.Run(t);
    return t.Finish();
}
if (args is ["--history-cost"])
{
    t.Check("process history sampler cost", () =>
    {
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        var history = new ProcessHistory();
        using var windows = WindowsProcessSensor.WatchHistory(7, CancellationToken.None).GetEnumerator();
        True(windows.MoveNext(), "no warmup");
        history.Record(windows.Current);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var cpu = self.TotalProcessorTime;
        while (windows.MoveNext()) history.Record(windows.Current);
        double cpuMs = (self.TotalProcessorTime - cpu).TotalMilliseconds;
        double elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Equal(7, history.Query(Guid.Empty).History!.Count);
        Console.WriteLine(FormattableString.Invariant($"History 6 windows: elapsedMs={elapsedMs:F1} cpuMs={cpuMs:F3} percentOneCpu={100 * cpuMs / elapsedMs:F3}"));
    });
    return t.Finish();
}
if (args is ["--process-events"])
{
    ProcessEventTests.Live(t);
    return t.Finish();
}
if (args.Length != 0) return 2;
ProcessEventTests.Schema(t);
ProcessRecoveryTests.Run(t);
BuildWorkerPriorityTests.Run(t);
t.Check("journal lowers and restores the test process priority", () => {
    using var self = System.Diagnostics.Process.GetCurrentProcess();
    var actuator = new ProcessSettingsActuator(self.SafeHandle);
    var target = actuator.PriorityClass;
    string original = self.PriorityClass.ToString();
    string requested = original == "BelowNormal" ? "Idle" : "BelowNormal";
    var dir = Directory.CreateTempSubdirectory("adaptiveos-process-priority-");
    try
    {
        string path = Path.Combine(dir.FullName, "journal.json");
        var modules = new Dictionary<string, IJournalActuator> { [ProcessSettingsActuator.Module] = actuator };
        using (var journal = new ChangeJournal(path, modules))
        {
            Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, target, requested, "windows-test")?.State);
            self.Refresh();
            Equal(requested, self.PriorityClass.ToString());
        }
        using var reopened = new ChangeJournal(path, modules);
        reopened.Reconcile();
        reopened.RestoreAll();
        Equal(JournalState.Reverted, reopened.Entries.Single().State);
        self.Refresh();
        Equal(original, self.PriorityClass.ToString());
        Console.WriteLine($"Priority trial {original} -> {requested} -> {self.PriorityClass}; journal {reopened.Entries.Single().State}");
        Throws<InvalidDataException>(() => actuator.Read(new(target.Kind, target.Identity + "1")));
    }
    finally { dir.Delete(recursive: true); }
});
t.Check("journal restores IO priority, memory priority, EcoQoS and CPU sets", () => {
    using var self = System.Diagnostics.Process.GetCurrentProcess();
    var actuator = new ProcessSettingsActuator(self.SafeHandle);
    var dir = Directory.CreateTempSubdirectory("adaptiveos-process-settings-");
    try
    {
        using var journal = new ChangeJournal(Path.Combine(dir.FullName, "journal.json"),
            new Dictionary<string, IJournalActuator> { [ProcessSettingsActuator.Module] = actuator });
        var cpu = WindowsCpuSets.ReadTopology(self.SafeHandle).First(p => !p.RealTime && (!p.Allocated || p.AllocatedToProcess));
        string cpuId = cpu.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var target in new[] { actuator.IoPriority, actuator.MemoryPriority, actuator.EcoQos, actuator.CpuSets })
        {
            string original = actuator.Read(target)!;
            string requested = target.Kind switch
            {
                "process-io-priority" => original == "low" ? "very-low" : "low",
                "process-memory-priority" => original == "3" ? "2" : "3",
                "process-default-cpu-sets" => original == cpuId ? "default" : cpuId,
                _ => original == "eco" ? "automatic" : "eco"
            };
            Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, target, requested, "windows-test")?.State);
            Equal(requested, actuator.Read(target));
            journal.RestoreAll();
            Equal(original, actuator.Read(target));
            Equal(JournalState.Reverted, journal.Entries.Last().State);
            Console.WriteLine($"{target.Kind} {original} -> {requested} -> {actuator.Read(target)}");
        }
    }
    finally { dir.Delete(recursive: true); }
});

t.Check("CPU counters advance", () => {
    var first = WindowsTelemetry.ReadCpu();
    Thread.Sleep(250);
    var second = WindowsTelemetry.ReadCpu();
    True(second.Kernel > first.Kernel, "kernel time did not advance");
    if (WindowsTelemetry.GetActiveProcessorGroupCount() == 1)
        True(first.BusyPercent(second) is >= 0 and <= 100, "busy percent out of range");
});
t.Check("memory totals", () => {
    var (total, available) = WindowsTelemetry.ReadMemory();
    True(total > 0 && available > 0 && available <= total, $"total={total} available={available}");
});
t.Check("power source", () => {
    var (source, percent) = WindowsTelemetry.ReadPower();
    True(source is "online" or "offline" or "unknown", source);
    True(percent is null or >= 0 and <= 100, $"percent={percent}");
});
t.Check("active scheme", () => True(WindowsTelemetry.ReadPlan() != Guid.Empty, "empty scheme GUID"));
t.Check("snapshot scope is stable SHA-256", () => {
    string scope = SnapshotScope.Current();
    Equal(64, scope.Length);
    Equal(scope, SnapshotScope.Current());
});
t.Check("power notification registers", () => {
    using var events = new PowerNotifications();
    Equal(0u, events.ErrorCode);
});
t.Check("monitor emits one sample", () => {
    var samples = new List<TelemetrySample>();
    Equal(0, TelemetryMonitor.Run(1, false, CancellationToken.None, samples.Add));
    Equal(1, samples.Count);
    var sample = samples[0];
    True(sample.CpuStatus is "ok" or "multiple-processor-groups", sample.CpuStatus);
    True(sample.WindowMs >= 250, $"windowMs={sample.WindowMs}");
    Equal<int?>(null, sample.NextIntervalMs);
});
t.Check("monitor honours cancellation", () => {
    using var stop = new CancellationTokenSource();
    stop.Cancel();
    Equal(TelemetryMonitor.Cancelled, TelemetryMonitor.Run(null, true, stop.Token, _ => { }));
});
t.Check("inventory reads", () => True(HardwareInventory.Read() is not null, "null inventory"));

t.Check("process sensor matches current process identity and CPU time", () => {
    using var self = System.Diagnostics.Process.GetCurrentProcess();
    long lower = self.TotalProcessorTime.Ticks;
    var rows = WindowsProcessSensor.ReadSnapshot().Processes;
    long upper = self.TotalProcessorTime.Ticks;
    var row = rows.Single(p => p.Pid == Environment.ProcessId);
    Equal(self.StartTime.ToUniversalTime(), row.StartedUtc.UtcDateTime);
    Equal((uint)self.SessionId, row.SessionId);
    True(string.Equals(Path.GetFileName(Environment.ProcessPath), row.Name, StringComparison.OrdinalIgnoreCase),
        "unexpected executable name");
    True(lower <= row.CpuTicks && row.CpuTicks <= upper, $"process CPU ticks {row.CpuTicks}, bounds {lower}..{upper}");
    True(rows.All(p => p.Pid != 0), "idle time must not be attributed to a process");
});
t.Check("process sensor counts known file IO", () => {
    const int writtenBytes = 256 * 1024;
    const int readBytes = 64 * 1024;
    string file = Path.GetTempFileName();
    try
    {
        ProcessReading ReadSelf() => WindowsProcessSensor.ReadSnapshot().Processes.Single(p => p.Pid == Environment.ProcessId);
        var before = ReadSelf();
        File.WriteAllBytes(file, new byte[writtenBytes]);
        var afterWrite = ReadSelf();
        using var stream = File.OpenRead(file);
        stream.ReadExactly(new byte[readBytes]);
        var afterRead = ReadSelf();
        True(afterWrite.WriteBytes - before.WriteBytes >= writtenBytes, "missing file write");
        True(afterRead.ReadBytes - afterWrite.ReadBytes >= readBytes, "missing file read");
    }
    finally { File.Delete(file); }
});

return t.Finish();
