// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Security.Principal;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;

namespace AdaptiveOS.Service;

internal sealed class ServiceRuntime(bool validation)
{
    private const int CrashLimit = 3;
    // Values 1–3 count starts that have yet to record a clean stop. 4 latches safe mode.
    private const int SafeModeMarker = CrashLimit + 1;
    private const string ValidationModule = "service-validation";
    private static readonly JournalTarget ValidationTarget = new("file", "validation-marker");
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly string CrashPath = Path.Combine(Data, "run-state");
    private static readonly string MarkerPath = Path.Combine(Data, "validation-marker");
    private readonly Dictionary<uint, (Process Reporter, SessionState State)> sessions = [];
    private readonly object runtimeGate = new();
    private readonly AutomaticBuildThrottle throttle = new(Path.Combine(Data, "build-throttle.enabled"));
    private TelemetrySample? latest;
    private readonly ProcessHistory history = new();
    private ProcessActivitySample? latestActivity;
    private volatile bool historyUnavailable;
    private bool safeMode;
    private int crashes;

    public void Run(Action ready, CancellationToken stop)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!identity.IsSystem) throw new UnauthorizedAccessException("The service must run as LocalSystem.");

        using var journal = OpenJournal(Path.Combine(Data, "journal.json"));
        int previous = ReadCrashMarker();
        crashes = Math.Min(previous, CrashLimit);
        safeMode = crashes == CrashLimit;
        WriteCrashMarker(safeMode ? SafeModeMarker : crashes + 1);

        if (safeMode)
        {
            throttle.SetEnabled(journal, false);
            journal.RestoreAll();
        }
        else
        {
            throttle.ReleaseAll(journal);
            journal.Reconcile();
        }

        using var pipe = new ServicePipe();
        try { RunWorkersAsync(pipe, journal, ready, stop).GetAwaiter().GetResult(); }
        finally
        {
            foreach (var (reporter, _) in sessions.Values) reporter.Dispose();
            throttle.ReleaseAll(journal);
        }
        if (!safeMode) WriteCrashMarker(0);
    }

    public static void RestoreOffline()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator) && !identity.IsSystem)
            throw new UnauthorizedAccessException("Recovery requires an elevated administrator.");

        using var journal = OpenJournal(Path.Combine(Data, "journal.json"));
        int active = journal.Entries.Count(entry => entry.State is JournalState.Pending or JournalState.Applied);
        journal.RestoreAll();
        if (journal.Entries.Any(entry => entry.State == JournalState.Conflict))
            throw new InvalidOperationException("Journal conflicts require review before uninstalling.");
        Console.WriteLine($"Offline journal recovery verified {active} active entries.");
    }

    private async Task RunWorkersAsync(ServicePipe pipe, ChangeJournal journal, Action ready, CancellationToken stop)
    {
        using var workers = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var pipeTask = pipe.ServeAsync((command, administrator, session, observation, historyId, worker) =>
        {
            lock (runtimeGate)
            {
                try { return Handle(journal, command, administrator, session, observation, historyId, worker); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or AggregateException or System.ComponentModel.Win32Exception)
                {
                    Console.Error.WriteLine(e);
                    return new("journal-operation-failed");
                }
            }
        }, workers.Token);
        var historyTask = Task.Run(() => RecordProcessHistory(journal, workers.Token));
        var telemetryTask = Task.Run(() => TelemetryMonitor.Run(null, true, workers.Token,
            sample => Volatile.Write(ref latest, sample)));
        try
        {
            ready();
            await Task.WhenAny(pipeTask, telemetryTask, historyTask);
        }
        finally
        {
            await workers.CancelAsync();
            try { await Task.WhenAll(pipeTask, telemetryTask, historyTask); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        }

        if (!stop.IsCancellationRequested)
            throw new InvalidOperationException("A service worker stopped unexpectedly.");
    }

    private void RecordProcessHistory(ChangeJournal journal, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                foreach (var sample in WindowsProcessSensor.WatchHistory(null, stop, (window, current, cpu) =>
                {
                    lock (runtimeGate)
                    {
                        if (!safeMode && !stop.IsCancellationRequested)
                            throttle.Observe(journal, window, current, cpu,
                                sessions.Values.Where(pair => !pair.Reporter.HasExited).Select(pair => pair.State));
                    }
                }))
                {
                    history.Record(sample);
                    Volatile.Write(ref latestActivity, sample);
                    historyUnavailable = false;
                }
            }
            catch (Exception error) when (error is IOException or InvalidDataException or OverflowException or ArgumentException or
                AggregateException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
            {
                historyUnavailable = true;
                Volatile.Write(ref latestActivity, null);
                lock (runtimeGate) throttle.ReleaseAll(journal);
                stop.WaitHandle.WaitOne(TimeSpan.FromSeconds(15));
            }
        }
    }

    private ServiceResponse Handle(ChangeJournal journal, ServiceCommand command, bool administrator,
        ServicePipe.PipeSession? session, SessionObservation? observation, Guid? historyId, WorkerInstance? worker)
    {
        if (command is ServiceCommand.BuildThrottleStatus or ServiceCommand.EnableBuildThrottle or ServiceCommand.DisableBuildThrottle)
        {
            if (!administrator) return new("access-denied");
            if (command == ServiceCommand.EnableBuildThrottle && safeMode) return new("safe-mode");
            if (command != ServiceCommand.BuildThrottleStatus)
                throttle.SetEnabled(journal, command == ServiceCommand.EnableBuildThrottle);
            return new(null, BuildThrottle: throttle.Status);
        }
        if (command == ServiceCommand.ProcessHistory)
        {
            if (!administrator) return new("access-denied");
            if (!historyId.HasValue) return new("invalid-request");
            var result = history.Query(historyId.Value);
            if (!historyUnavailable) return result;
            return result.History is { Count: 0 } ? new("history-unavailable") : result with { HistoryDelayed = true };
        }
        if (command is ServiceCommand.SessionStatus or ServiceCommand.SessionUpdate or
            ServiceCommand.ProcessCandidates or ServiceCommand.LowerWorkerPriority)
            return HandleSession(journal, command, administrator, session, observation, worker);

        if (command != ServiceCommand.Status)
        {
            if (!administrator) return new("access-denied");
            try
            {
                switch (command)
                {
                    case ServiceCommand.ResetSafeMode:
                        if (safeMode)
                        {
                            journal.RestoreAll();
                            WriteCrashMarker(1);
                            safeMode = false;
                            crashes = 0;
                        }
                        break;
                    case ServiceCommand.ValidationApply when validation:
                        if (safeMode) return new("safe-mode");
                        journal.Apply(ValidationModule, ValidationTarget, "present", ValidationModule);
                        break;
                    case ServiceCommand.RestoreAll:
                        throttle.SetEnabled(journal, false);
                        journal.RestoreAll();
                        break;
                    case ServiceCommand.ValidationRestore when validation:
                        journal.RestoreAll();
                        break;
                    default: return new("validation-disabled");
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                InvalidOperationException or AggregateException)
            {
                Console.Error.WriteLine(error);
                return new("journal-operation-failed");
            }
        }

        var entries = journal.Entries;
        int conflicts = entries.Count(entry => entry.State == JournalState.Conflict);
        return new(command == ServiceCommand.RestoreAll && conflicts != 0 ? "restore-conflict" : null,
            new(Environment.ProcessId, safeMode, crashes,
            entries.Count(entry => entry.State is JournalState.Pending or JournalState.Applied), conflicts,
            validation ? ValidationMarker.Exists() : null, Volatile.Read(ref latest)));
    }

    private ServiceResponse HandleSession(ChangeJournal journal, ServiceCommand command, bool administrator,
        ServicePipe.PipeSession? session, SessionObservation? observation, WorkerInstance? worker)
    {
        if (session is null || (command != ServiceCommand.SessionStatus && !administrator))
            return new("access-denied");
        if (command == ServiceCommand.LowerWorkerPriority && safeMode) return new("safe-mode");

        foreach (uint id in sessions.Keys.ToArray())
        {
            var reporter = sessions[id].Reporter;
            if (!reporter.HasExited) continue;
            sessions.Remove(id);
            reporter.Dispose();
        }

        bool hasPrevious = sessions.TryGetValue(session.SessionId, out var previous);
        if (command == ServiceCommand.SessionStatus)
            return new(null, Session: hasPrevious ? previous.State : null);
        if (command is ServiceCommand.ProcessCandidates or ServiceCommand.LowerWorkerPriority)
        {
            if (!hasPrevious) return new("foreground-unavailable");
            var activity = Volatile.Read(ref latestActivity);
            try
            {
                var current = WindowsProcessSensor.ReadSnapshot();
                var selection = ProcessCandidatePreview.Select(previous.State, activity, current.Processes, current.Utc);
                if (command == ServiceCommand.ProcessCandidates || selection.Candidates is null) return selection;
                if (worker == null || !selection.Candidates.Processes.Any(p =>
                    p.Pid == worker.Pid && p.StartedUtc.ToFileTime() == worker.CreatedFileTime))
                    return new("worker-not-selected");
                return BuildWorkerPriority.Lower(journal, worker);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or OverflowException)
            {
                return new("sample-unavailable");
            }
        }

        if (observation is null) return new("invalid-request");
        throttle.OnForeground(journal, session.SessionId, observation.ForegroundProcessId);
        var state = new SessionState(session.SessionId, session.ProcessId, DateTimeOffset.UtcNow, observation);
        if (hasPrevious && previous.State.AgentProcessId == session.ProcessId)
        {
            sessions[session.SessionId] = (previous.Reporter, state);
            return new(null);
        }

        Process? process = null;
        try
        {
            process = Process.GetProcessById(session.ProcessId);
            // Keep the original process handle so session state cannot outlive it or be attached to a reused PID.
            _ = process.SafeHandle;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or
            System.ComponentModel.Win32Exception)
        {
            process?.Dispose();
            return new("reporter-unavailable");
        }
        sessions[session.SessionId] = (process, state);
        if (hasPrevious) previous.Reporter.Dispose();
        return new(null);
    }

    internal static ChangeJournal OpenJournal(string path) =>
        new(path, new Dictionary<string, IJournalActuator>
        {
            [ValidationModule] = new ValidationMarker(),
            [ProcessSettingsActuator.Module] = new ProcessJournalRecovery(),
        });

    private static int ReadCrashMarker()
    {
        int value;
        try
        {
            using var input = File.OpenRead(CrashPath);
            value = input.ReadByte();
            if (input.ReadByte() != -1) throw new InvalidDataException("Invalid service run state.");
        }
        catch (FileNotFoundException) { return 0; }

        return value is >= 0 and <= SafeModeMarker ? value
            : throw new InvalidDataException("Invalid service run state.");
    }

    private static void WriteCrashMarker(int value)
    {
        string temporary = Path.Combine(Data, "run-state.new");
        using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            output.WriteByte((byte)value);
            output.Flush(flushToDisk: true);
        }
        File.Move(temporary, CrashPath, overwrite: true);
    }

    private sealed class ValidationMarker : IJournalActuator
    {
        public static bool Exists()
        {
            try
            {
                _ = File.GetAttributes(MarkerPath);
                return true;
            }
            catch (FileNotFoundException) { return false; }
        }

        public string Read(JournalTarget target)
        {
            if (target != ValidationTarget) throw new InvalidDataException("Invalid validation target.");
            return Exists() ? "present" : "absent";
        }

        public void Write(JournalTarget target, string value)
        {
            if (target != ValidationTarget) throw new InvalidDataException("Invalid validation target.");
            if (value == "absent") File.Delete(MarkerPath);
            else if (value == "present")
            {
                using var output = new FileStream(MarkerPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                output.Flush(flushToDisk: true);
            }
            else throw new InvalidDataException("Invalid validation marker value.");
        }
    }
}
