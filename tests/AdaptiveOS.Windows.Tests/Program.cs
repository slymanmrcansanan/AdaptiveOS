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

// Read-only smoke tests against the live machine. None of these query the dGPU.
var t = new TestRunner();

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

return t.Finish();
