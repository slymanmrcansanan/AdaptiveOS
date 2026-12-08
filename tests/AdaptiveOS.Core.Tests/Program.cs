// SPDX-License-Identifier: GPL-3.0-or-later
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using AdaptiveOS.Core;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

var t = new TestRunner();

t.Check("anti-cheat catalog matches exact names and anchored prefixes", () => {
    Equal("Riot Vanguard", AntiCheatCatalog.FamilyForService("VGK"));
    Equal<string?>(null, AntiCheatCatalog.FamilyForService("vgkHelper"));
    Equal("Easy Anti-Cheat", AntiCheatCatalog.FamilyForService("easyanticheat_eos"));
    Equal<string?>(null, AntiCheatCatalog.FamilyForService("MyEasyAntiCheat"));
});

var cpu = new CpuTimes(200, 300, 100);
t.Check("kernel includes idle", () => Equal(60d, cpu.BusyPercent(new(240, 360, 140))));
t.Check("fully idle", () => Equal(0d, cpu.BusyPercent(new(210, 310, 100))));
t.Check("fully busy", () => Equal(100d, cpu.BusyPercent(new(200, 310, 100))));
t.Check("zero window", () => Equal(null, cpu.BusyPercent(cpu)));
t.Check("counter regressed", () => Equal(null, cpu.BusyPercent(new(200, 299, 101))));
t.Check("inconsistent idle", () => Equal(null, cpu.BusyPercent(new(250, 310, 100))));
t.Check("idle exceeds kernel despite user time", () => Equal(null, cpu.BusyPercent(new(220, 310, 200))));
t.Check("missing battery", () => Equal(("online", (int?)null), PowerSource.Decode(1, 128, 0)));
t.Check("unknown power", () => Equal(("unknown", (int?)null), PowerSource.Decode(255, 255, 255)));
t.Check("empty battery", () => Equal(("offline", (int?)0), PowerSource.Decode(0, 4, 0)));
t.Check("AC load", () => Equal(1000, SamplingPolicy.NextIntervalMs(40, "online", 5000)));
t.Check("AC idle", () => Equal(5000, SamplingPolicy.NextIntervalMs(20, "online", 1000)));
t.Check("hysteresis", () => Equal(5000, SamplingPolicy.NextIntervalMs(30, "online", 5000)));
t.Check("battery budget", () => Equal(5000, SamplingPolicy.NextIntervalMs(97, "offline", 1000)));
t.Check("unknown load", () => Equal(5000, SamplingPolicy.NextIntervalMs(null, "online", 1000)));

var process = new ProcessReading(12, DateTimeOffset.UnixEpoch, "worker", 20_000_000, 450, 600);
t.Check("process deltas use the measured interval", () => {
    var next = process with { CpuTicks = 50_000_000, ReadBytes = 500, WriteBytes = 900 };
    var row = ProcessActivitySample.Compare([process], [next], process.StartedUtc, TimeSpan.FromSeconds(2)).Processes.Single();
    Equal("ok", row.Status);
    Equal(3000d, row.CpuMs);
    Equal(150d, row.PercentOfOneLogicalCpu);
    Equal(50L, row.IoReadBytes);
    Equal(300L, row.IoWriteBytes);
});
t.Check("recycled PID never inherits old CPU or IO", () => {
    var replacement = process with { StartedUtc = process.StartedUtc.AddTicks(1), CpuTicks = 90_000_000 };
    var rows = ProcessActivitySample.Compare([process, process with { Pid = 20 }], [replacement],
        replacement.StartedUtc, TimeSpan.FromSeconds(1)).Processes;
    var row = rows.Single();
    Equal(replacement.StartedUtc, row.StartedUtc);
    Equal("no-baseline", row.Status);
    True(row.CpuMs is null && row.IoReadBytes is null && row.IoWriteBytes is null, "mixed process instances");
});
t.Check("counter regression preserves other process metrics", () => {
    var next = process with { CpuTicks = 1, WriteBytes = 601 };
    var row = ProcessActivitySample.Compare([process], [next], process.StartedUtc, TimeSpan.FromSeconds(1)).Processes.Single();
    Equal("invalid-delta", row.Status);
    Equal<double?>(null, row.PercentOfOneLogicalCpu);
    Equal(0L, row.IoReadBytes);
    Equal(1L, row.IoWriteBytes);
    Throws<ArgumentOutOfRangeException>(() => ProcessActivitySample.Compare([], [], process.StartedUtc, TimeSpan.Zero));
});

var original = Guid.NewGuid();
var applied = Guid.NewGuid();
var shot = new PlanSnapshot(1, "test", DateTimeOffset.UtcNow, original);
t.Check("restore exact custom plan", () => Equal("would-restore-original", shot.CheckRollback(applied, applied)));
t.Check("idempotent rollback", () => Equal("already-original", shot.CheckRollback(original, applied)));
t.Check("external change", () => Equal("conflict", shot.CheckRollback(Guid.NewGuid(), applied)));

var dir = Directory.CreateTempSubdirectory("adaptiveos-tests-");
try
{
    string path = Path.Combine(dir.FullName, "plan.json");
    shot.SaveNew(path);
    t.Check("persist and reopen", () => Equal(shot, PlanSnapshot.Load(path, "test")));
    t.Check("preserve existing snapshot", () => {
        Throws<IOException>(() => (shot with { OriginalScheme = applied }).SaveNew(path));
        Equal(shot, PlanSnapshot.Load(path, "test"));
    });
    t.Check("foreign scope", () => Throws<InvalidDataException>(() => PlanSnapshot.Load(path, "other")));
    t.Check("concurrent publication", () => {
        string race = Path.Combine(dir.FullName, "race.json");
        int writers = 0;
        Parallel.For(0, 8, _ => {
            try { shot.SaveNew(race); Interlocked.Increment(ref writers); }
            catch (IOException) { }
        });
        Equal(1, writers);
        Equal(shot, PlanSnapshot.Load(race, "test"));
    });
    t.Check("unsupported version", () => {
        string version = Path.Combine(dir.FullName, "future.json");
        (shot with { SchemaVersion = 2 }).SaveNew(version);
        Throws<InvalidDataException>(() => PlanSnapshot.Load(version, "test"));
    });
    t.Check("truncated snapshot", () => {
        File.WriteAllText(path, "{");
        Throws<JsonException>(() => PlanSnapshot.Load(path, "test"));
    });
    t.Check("duplicate snapshot keys", () => {
        File.WriteAllText(path, """{"schemaVersion":1,"schemaVersion":2}""");
        Throws<JsonException>(() => PlanSnapshot.Load(path, "test"));
    });
    t.Check("oversized snapshot", () => {
        File.WriteAllText(path, new string(' ', 4097));
        Throws<InvalidDataException>(() => PlanSnapshot.Load(path, "test"));
    });
}
finally { dir.Delete(recursive: true); }

JournalTests.Run(t);
ProcessCandidateTests.Run(t);

// The JSONL field order is read by tools/Compare-Telemetry.ps1 and tools/Measure-Monitor.ps1.
t.Check("sample JSON contract", () => {
    var sample = new TelemetrySample(1, DateTimeOffset.UnixEpoch, 1000.5, "timer", null, 12.5, "ok",
        8, 4, "online", 90, Guid.Empty, 5000);
    var names = JsonDocument.Parse(JsonSerializer.Serialize(sample, CoreJson.Options))
        .RootElement.EnumerateObject().Select(p => p.Name);
    Equal("schemaVersion,utc,windowMs,wake,notificationError,cpuBusyPercent,cpuStatus,totalPhysicalBytes," +
        "availablePhysicalBytes,acLine,batteryPercent,activeScheme,nextIntervalMs", string.Join(",", names));
});

t.Check("session update wire layout and validation", () => {
    var observation = new SessionObservation(123, 4_000, true, SessionPresence.Inactive, true);
    var payload = new byte[SessionObservation.EncodedSize];
    observation.Encode(payload);
    Equal("7B000000A00F00000302", Convert.ToHexString(payload));
    Equal(observation, SessionObservation.Decode(payload));
    Equal<SessionObservation?>(null, SessionObservation.Decode(payload.AsSpan(0, 9)));
    payload[8] = 0x80;
    Equal<SessionObservation?>(null, SessionObservation.Decode(payload));
    (observation with { ForegroundProcessId = 0 }).Encode(payload);
    Equal<SessionObservation?>(null, SessionObservation.Decode(payload));
    var unavailable = new SessionObservation(0, null, false, SessionPresence.NotPresent, true);
    unavailable.Encode(payload);
    Equal(unavailable, SessionObservation.Decode(payload));
    payload[9] = 3;
    Equal<SessionObservation?>(null, SessionObservation.Decode(payload));
});
t.Check("existing service status wire keys are preserved", () => {
    var state = new ServiceState(1, false, 0, 0, 0, null, null);
    using var document = JsonDocument.Parse(JsonSerializer.Serialize(new ServiceResponse(null, state), CoreJson.Options));
    Equal("error,state", string.Join(",", document.RootElement.EnumerateObject().Select(p => p.Name)));
});

t.Check("build contention uses a sustained window and separate entry and exit thresholds", () => {
    True(BuildThrottlePolicy.ShouldThrottle(75, 65, 15000, false), "entry boundary");
    True(!BuildThrottlePolicy.ShouldThrottle(74, 200, 15000, false), "spare machine");
    True(!BuildThrottlePolicy.ShouldThrottle(99, 64, 15000, false), "light worker");
    True(BuildThrottlePolicy.ShouldThrottle(55, 20, 15000, true), "retention boundary");
    True(!BuildThrottlePolicy.ShouldThrottle(54, 80, 15000, true), "machine recovered");
    True(!BuildThrottlePolicy.ShouldThrottle(99, 19, 15000, true), "build recovered");
    True(!BuildThrottlePolicy.ShouldThrottle(null, 100, 15000, true), "missing CPU");
    True(!BuildThrottlePolicy.ShouldThrottle(100, 100, 500, false), "short spike");
    True(!BuildThrottlePolicy.ShouldThrottle(100, 100, 40000, true), "suspend gap");
});

t.Check("history retains CPU and IO leaders, newest first, within wire limits", () => {
    var history = new ProcessHistory();
    var stamp = DateTimeOffset.UnixEpoch;
    var rows = Enumerable.Range(1, 20).Select(i => new ProcessActivity(i, stamp, new string('界', 256),
        "ok", i <= 5 ? i : 0, i, i > 15 ? long.MaxValue : 0, i > 15 ? long.MaxValue : 0)).ToArray();
    history.Record(new(1, stamp, 5000, rows));
    var first = history.Query(Guid.Empty).History!.Single();
    var detail = history.Query(first.Id);
    var processes = detail.Window!.Processes;
    Equal(10, processes.Count);
    Equal(5, processes[0].Pid);
    True(processes.Any(p => p.Pid == 20), "IO-only leader missing");
    True(processes.All(p => p.Name!.Length <= 96), "unbounded image name");
    True(JsonSerializer.SerializeToUtf8Bytes(detail, CoreJson.Options).Length <= 16384, "detail too large");
    for (int i = 1; i <= ProcessHistory.Capacity; i++) history.Record(new(1, stamp.AddSeconds(i), 5000, []));
    var index = history.Query(Guid.Empty);
    Equal(ProcessHistory.Capacity, index.History!.Count);
    Equal(stamp.AddSeconds(ProcessHistory.Capacity), index.History[0].Utc);
    Equal("history-expired", history.Query(first.Id).Error);
    True(JsonSerializer.SerializeToUtf8Bytes(index, CoreJson.Options).Length <= 16384, "index too large");
});

// CORE-01 boundary: Core stays free of Win32 so it builds and tests on any OS.
var core = typeof(CpuTimes).Assembly;
t.Check("core has no P/Invoke", () => {
    var native = core.GetTypes()
        .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
        .Select(method => $"{method.DeclaringType}.{method.Name}").ToList();
    True(native.Count == 0, "P/Invoke in Core: " + string.Join(", ", native));
});
t.Check("core targets no OS", () => {
    True(core.GetCustomAttribute<SupportedOSPlatformAttribute>() is null, "Core is OS-specific");
    var windowsOnly = core.GetReferencedAssemblies().Select(name => name.Name!)
        .Where(name => name is "Microsoft.Win32.Registry" or "System.Security.Principal.Windows" ||
            name.StartsWith("Presentation", StringComparison.Ordinal) ||
            name.StartsWith("System.Windows", StringComparison.Ordinal)).ToList();
    True(windowsOnly.Count == 0, "Windows-only references: " + string.Join(", ", windowsOnly));
});

return t.Finish();
