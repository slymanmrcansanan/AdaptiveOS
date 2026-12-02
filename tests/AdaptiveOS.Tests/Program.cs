// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;
using AdaptiveOS;
using Sampling = AdaptiveOS.Monitor;

int passed = 0;
int failed = 0;
void Check(string name, Action test)
{
    try { test(); Console.WriteLine($"PASS {name}"); passed++; }
    catch (Exception e) { Console.Error.WriteLine($"FAIL {name} - {e.Message}"); failed++; }
}
void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"Expected {expected}, got {actual}");
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}");
}

var cpu = new CpuTimes(200, 300, 100);
Check("kernel includes idle", () => Equal(60d, cpu.BusyPercent(new(240, 360, 140))));
Check("fully idle", () => Equal(0d, cpu.BusyPercent(new(210, 310, 100))));
Check("fully busy", () => Equal(100d, cpu.BusyPercent(new(200, 310, 100))));
Check("zero window", () => Equal(null, cpu.BusyPercent(cpu)));
Check("counter regressed", () => Equal(null, cpu.BusyPercent(new(200, 299, 101))));
Check("inconsistent idle", () => Equal(null, cpu.BusyPercent(new(250, 310, 100))));
Check("idle exceeds kernel despite user time", () => Equal(null, cpu.BusyPercent(new(220, 310, 200))));
Check("missing battery", () => Equal(("online", (int?)null), WindowsTelemetry.DecodePower(1, 128, 0)));
Check("unknown power", () => Equal(("unknown", (int?)null), WindowsTelemetry.DecodePower(255, 255, 255)));
Check("empty battery", () => Equal(("offline", (int?)0), WindowsTelemetry.DecodePower(0, 4, 0)));
Check("AC load", () => Equal(1000, Sampling.NextIntervalMs(40, "online", 5000)));
Check("AC idle", () => Equal(5000, Sampling.NextIntervalMs(20, "online", 1000)));
Check("hysteresis", () => Equal(5000, Sampling.NextIntervalMs(30, "online", 5000)));
Check("battery budget", () => Equal(5000, Sampling.NextIntervalMs(97, "offline", 1000)));
Check("unknown load", () => Equal(5000, Sampling.NextIntervalMs(null, "online", 1000)));

var original = Guid.NewGuid();
var applied = Guid.NewGuid();
var shot = new PlanSnapshot(1, "test", DateTimeOffset.UtcNow, original);
Check("restore exact custom plan", () => Equal("would-restore-original", shot.CheckRollback(applied, applied)));
Check("idempotent rollback", () => Equal("already-original", shot.CheckRollback(original, applied)));
Check("external change", () => Equal("conflict", shot.CheckRollback(Guid.NewGuid(), applied)));

var dir = Directory.CreateTempSubdirectory("adaptiveos-tests-");
try
{
    string path = Path.Combine(dir.FullName, "plan.json");
    shot.SaveNew(path);
    Check("persist and reopen", () => Equal(shot, PlanSnapshot.Load(path, "test")));
    Check("preserve existing snapshot", () => {
        Throws<IOException>(() => (shot with { OriginalScheme = applied }).SaveNew(path));
        Equal(shot, PlanSnapshot.Load(path, "test"));
    });
    Check("foreign scope", () => Throws<InvalidDataException>(() => PlanSnapshot.Load(path, "other")));
    Check("concurrent publication", () => {
        string race = Path.Combine(dir.FullName, "race.json");
        int writers = 0;
        Parallel.For(0, 8, _ => {
            try { shot.SaveNew(race); Interlocked.Increment(ref writers); }
            catch (IOException) { }
        });
        Equal(1, writers);
        Equal(shot, PlanSnapshot.Load(race, "test"));
    });
    Check("unsupported version", () => {
        string version = Path.Combine(dir.FullName, "future.json");
        (shot with { SchemaVersion = 2 }).SaveNew(version);
        Throws<InvalidDataException>(() => PlanSnapshot.Load(version, "test"));
    });
    Check("truncated snapshot", () => {
        File.WriteAllText(path, "{");
        Throws<JsonException>(() => PlanSnapshot.Load(path, "test"));
    });
    Check("duplicate snapshot keys", () => {
        File.WriteAllText(path, """{"schemaVersion":1,"schemaVersion":2}""");
        Throws<JsonException>(() => PlanSnapshot.Load(path, "test"));
    });
    Check("oversized snapshot", () => {
        File.WriteAllText(path, new string(' ', 4097));
        Throws<InvalidDataException>(() => PlanSnapshot.Load(path, "test"));
    });
}
finally { dir.Delete(recursive: true); }
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
