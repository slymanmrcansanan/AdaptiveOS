// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using AdaptiveOS.Core;

namespace AdaptiveOS.Platform;

/// <summary>Sampling loop. The caller decides where samples go (CLI stdout today, service pipeline later).</summary>
public static class TelemetryMonitor
{
    public const int Cancelled = 130;

    public static int Run(int? count, bool watch, CancellationToken stop, Action<TelemetrySample> sink)
    {
        using var events = watch ? new PowerNotifications() : null;
        WaitHandle[] waits = events is null ? [stop.WaitHandle] : [stop.WaitHandle, events.Signal];
        bool singleGroup = WindowsTelemetry.GetActiveProcessorGroupCount() == 1;
        var previous = WindowsTelemetry.ReadCpu();
        long start = Stopwatch.GetTimestamp();
        int interval = 1000;
        for (long index = 0; count is null || index < count; index++)
        {
            int wake = WaitHandle.WaitAny(waits, interval);
            if (wake == 0) return Cancelled;
            // Coalesce power events, including the initial callback, into a usable CPU window.
            double remaining = 250 - Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (remaining > 0 && stop.WaitHandle.WaitOne((int)Math.Ceiling(remaining))) return Cancelled;
            var current = WindowsTelemetry.ReadCpu();
            long end = Stopwatch.GetTimestamp();
            double? busy = singleGroup ? previous.BusyPercent(current) : null;
            var mem = WindowsTelemetry.ReadMemory();
            var power = WindowsTelemetry.ReadPower();
            interval = SamplingPolicy.NextIntervalMs(busy, power.Source, interval);
            sink(new TelemetrySample(
                SchemaVersion: 1, Utc: DateTimeOffset.UtcNow,
                WindowMs: Math.Round(Stopwatch.GetElapsedTime(start, end).TotalMilliseconds, 1),
                Wake: wake == 1 ? "power-notification" : "timer",
                NotificationError: events?.ErrorCode,
                CpuBusyPercent: busy,
                CpuStatus: busy.HasValue ? "ok" : (singleGroup ? "invalid-delta" : "multiple-processor-groups"),
                TotalPhysicalBytes: mem.Total, AvailablePhysicalBytes: mem.Available,
                AcLine: power.Source, BatteryPercent: power.Percent,
                ActiveScheme: WindowsTelemetry.ReadPlan(), NextIntervalMs: watch ? interval : null));
            previous = current;
            start = end;
        }
        return 0;
    }
}
