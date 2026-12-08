// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public sealed record ProcessReading(int Pid, DateTimeOffset StartedUtc, string? Name,
    long CpuTicks, long ReadBytes, long WriteBytes)
{
    public uint SessionId { get; init; }
}

public sealed record ProcessActivity(int Pid, DateTimeOffset StartedUtc, string? Name, string Status,
    double? CpuMs, double? PercentOfOneLogicalCpu, long? IoReadBytes, long? IoWriteBytes);

public sealed record ProcessActivitySample(int SchemaVersion, DateTimeOffset Utc, double WindowMs,
    IReadOnlyList<ProcessActivity> Processes)
{
    public static ProcessActivitySample Compare(IEnumerable<ProcessReading> before,
        IEnumerable<ProcessReading> after, DateTimeOffset utc, TimeSpan window)
    {
        if (window <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(window));
        var baseline = before.ToDictionary(p => (p.Pid, p.StartedUtc));
        var rows = new List<ProcessActivity>();
        foreach (var p in after)
        {
            if (!baseline.TryGetValue((p.Pid, p.StartedUtc), out var old))
            {
                rows.Add(new(p.Pid, p.StartedUtc, p.Name, "no-baseline", null, null, null, null));
                continue;
            }

            long? cpu = Delta(old.CpuTicks, p.CpuTicks);
            long? read = Delta(old.ReadBytes, p.ReadBytes);
            long? written = Delta(old.WriteBytes, p.WriteBytes);
            string status = cpu.HasValue && read.HasValue && written.HasValue ? "ok" : "invalid-delta";
            rows.Add(new(p.Pid, p.StartedUtc, p.Name, status,
                cpu / (double)TimeSpan.TicksPerMillisecond,
                cpu.HasValue ? Math.Round(100d * cpu.Value / window.Ticks, 3) : null,
                read, written));
        }

        return new(1, utc, window.TotalMilliseconds,
            rows.OrderByDescending(p => p.CpuMs).ThenBy(p => p.Pid).ToArray());
    }

    private static long? Delta(long before, long after) =>
        before >= 0 && after >= before ? after - before : null;
}
