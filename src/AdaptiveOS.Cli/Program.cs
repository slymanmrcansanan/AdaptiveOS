// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AdaptiveOS;

internal static class Program
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };
    private const string Usage = """
        AdaptiveOS.Cli [sample | inventory | watch [count] | snapshot <new-file> |
                        rollback-check <snapshot> <expected-applied-scheme-guid>]
        JSON/JSONL on stdout. Ctrl+C stops watch. rollback-check is a read-only preview.
        """;

    internal static void Emit<T>(T value) => Console.WriteLine(JsonSerializer.Serialize(value, Json));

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
                case [] or ["sample"]: return Monitor.Run(1, false, stop.Token);
                case ["watch"]: return Monitor.Run(null, true, stop.Token);
                case ["watch", var n] when int.TryParse(n, out int count) && count > 0:
                    return Monitor.Run(count, true, stop.Token);
                case ["inventory"]: Emit(HardwareInventory.Read()); return 0;
                case ["snapshot", var path]:
                    var shot = new PlanSnapshot(1, PlanSnapshot.CurrentScope(), DateTimeOffset.UtcNow,
                        WindowsTelemetry.ReadPlan());
                    shot.SaveNew(path);
                    Emit(new { saved = Path.GetFullPath(path), originalScheme = shot.OriginalScheme });
                    return 0;
                case ["rollback-check", var path, var guid] when Guid.TryParse(guid, out var expected) && expected != Guid.Empty:
                    var original = PlanSnapshot.Load(path, PlanSnapshot.CurrentScope());
                    var current = WindowsTelemetry.ReadPlan();
                    string decision = original.CheckRollback(current, expected);
                    Emit(new { decision, originalScheme = original.OriginalScheme, current, expectedApplied = expected });
                    return decision == "conflict" ? 3 : 0;
                default: Console.Error.WriteLine(Usage); return 2;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or
            System.Security.SecurityException or ArgumentException or Win32Exception or InvalidDataException)
        {
            Console.Error.WriteLine(e is Win32Exception win ? $"{e.Message} Win32={win.NativeErrorCode}" : e.Message);
            return 1;
        }
        finally { Console.CancelKeyPress -= cancel; }
    }
}
