// SPDX-License-Identifier: GPL-3.0-or-later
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
    private TelemetrySample? latest;
    private bool safeMode;
    private int crashes;

    public void Run(Action ready, CancellationToken stop)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!identity.IsSystem) throw new UnauthorizedAccessException("The service must run as LocalSystem.");

        using var journal = OpenJournal();
        int previous = ReadCrashMarker();
        crashes = Math.Min(previous, CrashLimit);
        safeMode = crashes == CrashLimit;
        WriteCrashMarker(safeMode ? SafeModeMarker : crashes + 1);

        if (safeMode) journal.RestoreAll();
        else journal.Reconcile();

        using var pipe = new ServicePipe();
        RunWorkersAsync(pipe, journal, ready, stop).GetAwaiter().GetResult();
        if (!safeMode) WriteCrashMarker(0);
    }

    public static void RestoreOffline()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator) && !identity.IsSystem)
            throw new UnauthorizedAccessException("Recovery requires an elevated administrator.");

        using var journal = OpenJournal();
        int active = journal.Entries.Count(entry => entry.State is JournalState.Pending or JournalState.Applied);
        journal.RestoreAll();
        if (journal.Entries.Any(entry => entry.State == JournalState.Conflict))
            throw new InvalidOperationException("Journal conflicts require review before uninstalling.");
        Console.WriteLine($"Offline journal recovery verified {active} active entries.");
    }

    private async Task RunWorkersAsync(ServicePipe pipe, ChangeJournal journal, Action ready, CancellationToken stop)
    {
        using var workers = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var pipeTask = pipe.ServeAsync((command, administrator) => Handle(journal, command, administrator),
            workers.Token);
        var telemetryTask = Task.Run(() => TelemetryMonitor.Run(null, true, workers.Token,
            sample => Volatile.Write(ref latest, sample)));
        try
        {
            ready();
            await Task.WhenAny(pipeTask, telemetryTask);
        }
        finally
        {
            await workers.CancelAsync();
            try { await Task.WhenAll(pipeTask, telemetryTask); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        }

        if (!stop.IsCancellationRequested)
            throw new InvalidOperationException("A service worker stopped unexpectedly.");
    }

    private ServiceResponse Handle(ChangeJournal journal, ServiceCommand command, bool administrator)
    {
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
        return new(null, new(Environment.ProcessId, safeMode, crashes,
            entries.Count(entry => entry.State is JournalState.Pending or JournalState.Applied),
            entries.Count(entry => entry.State == JournalState.Conflict),
            validation ? ValidationMarker.Exists() : null, Volatile.Read(ref latest)));
    }

    private static ChangeJournal OpenJournal() =>
        new(Path.Combine(Data, "journal.json"), new Dictionary<string, IJournalActuator>
        {
            [ValidationModule] = new ValidationMarker(),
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
