// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Text.Json;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;

namespace AdaptiveOS.Cli;

internal static class Program
{
    private const string Usage = """
        AdaptiveOS.Cli [sample | inventory | watch [count] | snapshot <new-file> |
                        rollback-check <snapshot> <expected-applied-scheme-guid> |
                        service-status | session-status | restore-all | service-reset-safe-mode |
                        service-validation apply | service-validation restore]
        JSON/JSONL on stdout. Ctrl+C stops watch. rollback-check is a read-only preview.
        """;

    private static void Emit<T>(T value) => Console.WriteLine(JsonSerializer.Serialize(value, CoreJson.Options));

    private static int Request(ServiceCommand command, CancellationToken stop)
    {
        var response = ServicePipe.RequestAsync(command, stop).GetAwaiter().GetResult();
        Emit(response);
        return response.Error switch { null => 0, "restore-conflict" => 3, _ => 1 };
    }

    private static int Main(string[] args)
    {
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        try
        {
            switch (args)
            {
                case ["-h"] or ["--help"]: Console.WriteLine(Usage); return 0;
                case [] or ["sample"]: return TelemetryMonitor.Run(1, false, stop.Token, Emit);
                case ["watch"]: return TelemetryMonitor.Run(null, true, stop.Token, Emit);
                case ["watch", var n] when int.TryParse(n, out int count) && count > 0:
                    return TelemetryMonitor.Run(count, true, stop.Token, Emit);
                case ["service-status"]: return Request(ServiceCommand.Status, stop.Token);
                case ["session-status"]: return Request(ServiceCommand.SessionStatus, stop.Token);
                case ["restore-all"]: return Request(ServiceCommand.RestoreAll, stop.Token);
                case ["service-reset-safe-mode"]: return Request(ServiceCommand.ResetSafeMode, stop.Token);
                case ["service-validation", "apply"]: return Request(ServiceCommand.ValidationApply, stop.Token);
                case ["service-validation", "restore"]: return Request(ServiceCommand.ValidationRestore, stop.Token);
                case ["inventory"]: Emit(HardwareInventory.Read()); return 0;
                case ["snapshot", var path]:
                    var shot = new PlanSnapshot(1, SnapshotScope.Current(), DateTimeOffset.UtcNow,
                        WindowsTelemetry.ReadPlan());
                    shot.SaveNew(path);
                    Emit(new { saved = Path.GetFullPath(path), originalScheme = shot.OriginalScheme });
                    return 0;
                case ["rollback-check", var path, var guid] when Guid.TryParse(guid, out var expected) && expected != Guid.Empty:
                    var original = PlanSnapshot.Load(path, SnapshotScope.Current());
                    var current = WindowsTelemetry.ReadPlan();
                    string decision = original.CheckRollback(current, expected);
                    Emit(new { decision, originalScheme = original.OriginalScheme, current, expectedApplied = expected });
                    return decision == "conflict" ? 3 : 0;
                default: Console.Error.WriteLine(Usage); return 2;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return TelemetryMonitor.Cancelled; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or
            System.Security.SecurityException or ArgumentException or Win32Exception or InvalidDataException)
        {
            Console.Error.WriteLine(e is Win32Exception win ? $"{e.Message} Win32={win.NativeErrorCode}" : e.Message);
            return 1;
        }
        finally { Console.CancelKeyPress -= cancel; }
    }
}
