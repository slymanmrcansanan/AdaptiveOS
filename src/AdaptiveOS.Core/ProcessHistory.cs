// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public sealed record HistorySlot(Guid Id, DateTimeOffset Utc, double WindowMs);
public sealed record HistoryWindow(HistorySlot Slot, IReadOnlyList<ProcessActivity> Processes);

public sealed class ProcessHistory
{
    public const int Capacity = 60;
    private readonly Queue<HistoryWindow> windows = new(Capacity);
    private readonly object gate = new();

    public void Record(ProcessActivitySample sample)
    {
        var cpu = sample.Processes.Where(p => p.CpuMs > 0).OrderByDescending(p => p.CpuMs).ThenBy(p => p.Pid).Take(5);
        var io = sample.Processes.Where(p => p.IoReadBytes > 0 || p.IoWriteBytes > 0)
            .OrderByDescending(p => (decimal)(p.IoReadBytes ?? 0) + (p.IoWriteBytes ?? 0)).ThenBy(p => p.Pid).Take(5);
        var selected = cpu.Concat(io).DistinctBy(p => (p.Pid, p.StartedUtc))
            .Select(p => p.Name is { Length: > 96 } name ? p with { Name = name[..95] + "…" } : p).ToArray();
        var slot = new HistorySlot(Guid.NewGuid(), sample.Utc, sample.WindowMs);
        lock (gate)
        {
            if (windows.Count == Capacity) windows.Dequeue();
            windows.Enqueue(new(slot, selected));
        }
    }

    public ServiceResponse Query(Guid id)
    {
        lock (gate)
        {
            if (id == Guid.Empty) return new(null, History: windows.Reverse().Select(w => w.Slot).ToArray());
            var window = windows.FirstOrDefault(w => w.Slot.Id == id);
            return window is null ? new("history-expired") : new(null, Window: window);
        }
    }
}
