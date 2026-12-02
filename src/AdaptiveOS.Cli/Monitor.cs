// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;

namespace AdaptiveOS;

internal static class Monitor
{
    internal static int NextIntervalMs(double? busy, string source, int lastInterval)
    {
        if (busy is null || source != "online") return 5000;
        if (busy >= 40) return 1000;
        if (busy <= 20) return 5000;
        return lastInterval;
    }

    internal static int Run(int? count, bool watch, CancellationToken stop)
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
            if (wake == 0) return 130;
            // Coalesce power events, including the initial callback, into a usable CPU window.
            double remaining = 250 - Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (remaining > 0 && stop.WaitHandle.WaitOne((int)Math.Ceiling(remaining))) return 130;
            var current = WindowsTelemetry.ReadCpu();
            long end = Stopwatch.GetTimestamp();
            double? busy = singleGroup ? previous.BusyPercent(current) : null;
            var mem = WindowsTelemetry.ReadMemory();
            var power = WindowsTelemetry.ReadPower();
            interval = NextIntervalMs(busy, power.Source, interval);
            Program.Emit(new {
                schemaVersion = 1, utc = DateTimeOffset.UtcNow,
                windowMs = Math.Round(Stopwatch.GetElapsedTime(start, end).TotalMilliseconds, 1),
                wake = wake == 1 ? "power-notification" : "timer",
                notificationError = events?.ErrorCode,
                cpuBusyPercent = busy, cpuStatus = busy.HasValue ? "ok" :
                    (singleGroup ? "invalid-delta" : "multiple-processor-groups"),
                totalPhysicalBytes = mem.Total, availablePhysicalBytes = mem.Available,
                acLine = power.Source, batteryPercent = power.Percent,
                activeScheme = WindowsTelemetry.ReadPlan(), nextIntervalMs = watch ? (int?)interval : null
            });
            previous = current;
            start = end;
        }
        return 0;
    }
}
