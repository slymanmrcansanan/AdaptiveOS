// SPDX-License-Identifier: GPL-3.0-or-later
using AdaptiveOS.Core;
using AdaptiveOS.Platform;

namespace AdaptiveOS.Service;

// ServiceRuntime serializes these calls with session updates, user commands and panic recovery.
internal sealed class AutomaticBuildThrottle(string marker)
{
    private const string Owner = BuildThrottlePolicy.Owner;
    private readonly Dictionary<WorkerInstance, uint> managed = [];
    private bool enabled = File.Exists(marker);
    private double? cpu;
    private string decision = "waiting-for-sample";
    public BuildThrottleStatus Status => new(enabled, managed.Count, cpu, enabled || managed.Count > 0 ? decision : "off");

    public void SetEnabled(ChangeJournal journal, bool value)
    {
        if (value)
        {
            if (enabled) return;
            File.WriteAllText(marker, "");
            enabled = true;
            decision = "waiting-for-sample";
        }
        else
        {
            File.Delete(marker);
            enabled = false;
            ReleaseAll(journal);
        }
    }

    public void ReleaseAll(ChangeJournal journal)
    {
        journal.RestoreOwned(Owner);
        managed.Clear();
        decision = "released";
    }

    public void OnForeground(ChangeJournal journal, uint sessionId, uint foreground)
    {
        foreach (var (worker, session) in managed.ToArray())
            if (session == sessionId && (foreground == 0 || worker.Pid == foreground))
                Release(journal, worker);
    }

    private void Release(ChangeJournal journal, WorkerInstance worker)
    {
        journal.RestoreOwned(Owner, worker.JournalIdentity());
        managed.Remove(worker);
    }

    public void Observe(ChangeJournal journal, ProcessActivitySample sample, IReadOnlyList<ProcessReading> current,
        double? systemCpu, IEnumerable<SessionState> sessions)
    {
        cpu = systemCpu;
        if (!enabled && managed.Count == 0) return;
        var desired = new Dictionary<WorkerInstance, uint>();
        if (enabled && BuildThrottlePolicy.ShouldThrottle(systemCpu, 100, sample.WindowMs, owned: managed.Count > 0))
        {
            foreach (var session in sessions)
            {
                var candidates = ProcessCandidatePreview.Select(session, sample, current, DateTimeOffset.UtcNow).Candidates;
                if (candidates == null) continue;
                foreach (var row in candidates.Processes)
                {
                    var worker = new WorkerInstance(row.Pid, row.StartedUtc.ToFileTime());
                    if (BuildThrottlePolicy.ShouldThrottle(systemCpu, row.PercentOfOneLogicalCpu, sample.WindowMs,
                        managed.ContainsKey(worker))) desired[worker] = session.SessionId;
                }
            }
        }
        decision = "monitoring";
        foreach (var worker in managed.Keys.Except(desired.Keys).ToArray())
        {
            Release(journal, worker);
            decision = "released";
        }
        foreach (var (worker, sessionId) in desired)
        {
            if (managed.ContainsKey(worker)) continue;
            string identity = worker.JournalIdentity();
            var priority = new JournalTarget("process-priority", identity);
            if (journal.Entries.Any(e => e.Target == priority && e.State == JournalState.Conflict)) continue;
            // Track before writing so a failed partial rollback is retried even when the mode is disabled.
            managed.Add(worker, sessionId);
            var result = BuildWorkerPriority.Lower(journal, worker, automatic: true);
            if (result.Error != null)
            {
                Release(journal, worker);
                decision = result.Error;
            }
            else if (!journal.Entries.Any(e => e.Target == priority && e.Owner == Owner && e.State == JournalState.Applied))
                managed.Remove(worker); // The worker already had the requested priority.
        }
        if (managed.Count > 0) decision = "throttled";
    }
}
