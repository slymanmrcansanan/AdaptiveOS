// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;
using AdaptiveOS.Core;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

internal static class JournalTests
{
    private static readonly JournalTarget First = new("setting", "first");
    private static readonly JournalTarget Second = new("setting", "second");

    internal static void Run(TestRunner tests)
    {
        tests.Check("journal writes pending before the actuator", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            fixture.Actuator.BeforeWrite = _ => {
                using var document = JsonDocument.Parse(File.ReadAllText(fixture.Path));
                Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
                var entry = document.RootElement.GetProperty("entries")[0];
                Equal("pending", entry.GetProperty("state").GetString());
                Equal("original", entry.GetProperty("original").GetString());
                Equal("applied", entry.GetProperty("applied").GetString());
            };
            Equal(null, journal.Apply("fake", First, "original", "owner"));
            Equal(JournalState.Applied, journal.Apply("fake", First, "applied", "owner")!.State);
        });

        tests.Check("conditional apply preserves an unexpected original and owns no entry", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            Throws<InvalidOperationException>(() => journal.Apply("fake", First, "applied", "owner", "other"));
            Equal(0, fixture.Actuator.Writes.Count);
            Equal(0, journal.Entries.Count);
            Equal(JournalState.Applied, journal.Apply("fake", First, "applied", "owner", "original")!.State);
        });

        tests.Check("automatic release keeps manual and other workers' entries", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            journal.Apply("fake", First, "low", "auto");
            journal.Apply("fake", Second, "manual", "user");
            journal.RestoreOwned("auto", Second.Identity);
            Equal("low", fixture.Actuator.Values[First]);
            journal.RestoreOwned("auto", First.Identity);
            Equal("original", fixture.Actuator.Values[First]);
            Equal("manual", fixture.Actuator.Values[Second]);
            Equal(JournalState.Applied, journal.Entries.Last().State);
        });

        tests.Check("journal skips actuator when pending persistence fails", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            Directory.CreateDirectory(fixture.Path);
            bool failed = false;
            try { journal.Apply("fake", First, "applied", "owner"); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failed = true; }
            True(failed, "Expected journal publication to fail.");
            Equal(0, fixture.Actuator.Writes.Count);
            Equal(0, journal.Entries.Count);
            Directory.Delete(fixture.Path);
            Equal(JournalState.Applied, journal.Apply("fake", First, "applied", "owner")!.State);
        });

        tests.Check("journal rejects another open coordinator", () => {
            using var fixture = new Fixture();
            using (var journal = fixture.Open())
            {
                Throws<IOException>(() => { using var duplicate = fixture.Open(); });
                Equal(JournalState.Applied, journal.Apply("fake", First, "applied", "owner")!.State);
            }
            using var reopened = fixture.Open();
            Equal(JournalState.Applied, reopened.Entries.Single().State);
        });

        tests.Check("journal concurrent duplicate applies write once", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            var ids = new Guid[8];
            Parallel.For(0, ids.Length, index => ids[index] = journal.Apply("fake", First, "applied", "owner")!.Id);
            Equal(journal.Entries.Single().Id, ids.Distinct().Single());
            Equal(1, fixture.Actuator.Writes.Count);
        });

        tests.Check("journal enforces one owner across modules", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            int rejected = 0;
            Parallel.ForEach(new[] { "fake", "other" }, module => {
                try { journal.Apply(module, First, module, module); }
                catch (InvalidOperationException) { Interlocked.Increment(ref rejected); }
            });
            Equal(1, rejected);
            Equal(1, fixture.Actuator.Writes.Count);
            var winner = journal.Entries.Single();
            Equal(winner.Module, winner.Owner);
            Equal(winner.Applied, fixture.Actuator.Values[First]);
            journal.RestoreAll();
            Equal(JournalState.Applied, journal.Apply("other", First, "second owner", "other")!.State);
        });

        tests.Check("journal reconciles an interruption before mutation", () => {
            using var fixture = new Fixture();
            using (var journal = fixture.Open())
            {
                fixture.Actuator.BeforeWrite = _ => throw new IOException("interrupted before write");
                Throws<IOException>(() => journal.Apply("fake", First, "applied", "owner"));
                Equal(JournalState.Pending, journal.Entries.Single().State);
            }
            using var reopened = fixture.Open();
            reopened.Reconcile();
            Equal(JournalState.Reverted, reopened.Entries.Single().State);
            Equal(0, fixture.Actuator.Writes.Count);
        });

        tests.Check("journal reconciles and restores an interrupted apply", () => {
            using var fixture = new Fixture();
            using (var journal = fixture.Open())
            {
                fixture.Actuator.AfterWrite = _ => throw new IOException("interrupted after write");
                Throws<IOException>(() => journal.Apply("fake", First, "applied", "owner"));
            }
            fixture.Actuator.AfterWrite = null;
            using var reopened = fixture.Open();
            Equal(JournalState.Pending, reopened.Entries.Single().State);
            Equal("applied", fixture.Actuator.Values[First]);
            reopened.Reconcile();
            Equal(JournalState.Applied, reopened.Entries.Single().State);
            Equal(1, fixture.Actuator.Writes.Count);
            reopened.RestoreAll();
            Equal("original", fixture.Actuator.Values[First]);
            Equal(JournalState.Reverted, reopened.Entries.Single().State);
        });

        tests.Check("journal checks for drift before applying", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            int reads = 0;
            fixture.Actuator.BeforeRead = target => {
                if (++reads == 2) fixture.Actuator.Values[target] = "external";
            };
            Equal(JournalState.Conflict, journal.Apply("fake", First, "applied", "owner")!.State);
            Equal("external", fixture.Actuator.Values[First]);
            Equal(0, fixture.Actuator.Writes.Count);
        });

        tests.Check("a target that disappears during apply retires its entry", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            int reads = 0;
            fixture.Actuator.BeforeRead = target => {
                if (++reads == 2) fixture.Actuator.Values.Remove(target);
            };
            Equal(JournalState.Reverted, journal.Apply("fake", First, "applied", "owner")!.State);
            Equal(0, fixture.Actuator.Writes.Count);
            fixture.Actuator.AfterWrite = target => fixture.Actuator.Values.Remove(target);
            Equal(JournalState.Reverted, journal.Apply("fake", Second, "applied", "owner")!.State);
            Equal(1, fixture.Actuator.Writes.Count);
        });

        tests.Check("journal distinguishes failed verification from drift", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            fixture.Actuator.AfterWrite = target => fixture.Actuator.Values[target] = "original";
            Equal(JournalState.Failed, journal.Apply("fake", First, "applied", "owner")!.State);
            fixture.Actuator.AfterWrite = target => fixture.Actuator.Values[target] = "external";
            Equal(JournalState.Conflict, journal.Apply("fake", Second, "applied", "owner")!.State);
            journal.RestoreAll();
            Equal(2, fixture.Actuator.Writes.Count);
            Equal("external", fixture.Actuator.Values[Second]);
        });

        tests.Check("journal restores in reverse order and is idempotent", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            journal.Apply("fake", First, "applied", "owner");
            journal.Apply("fake", Second, "applied", "owner");
            journal.RestoreAll();
            journal.RestoreAll();
            Equal(4, fixture.Actuator.Writes.Count);
            Equal((Second, "original"), fixture.Actuator.Writes[2]);
            Equal((First, "original"), fixture.Actuator.Writes[3]);
            True(journal.Entries.All(entry => entry.State == JournalState.Reverted), "Expected all entries to be reverted.");
        });

        tests.Check("journal preserves external state during recovery and restore", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            journal.Apply("fake", First, "applied", "owner");
            journal.Apply("fake", Second, "applied", "owner");
            fixture.Actuator.Values[First] = "external";
            journal.Reconcile();
            fixture.Actuator.Values[Second] = "external";
            journal.RestoreAll();
            Equal(2, fixture.Actuator.Writes.Count);
            True(journal.Entries.All(entry => entry.State == JournalState.Conflict), "Expected two conflicts.");
            Equal("external", fixture.Actuator.Values[First]);
            Equal("external", fixture.Actuator.Values[Second]);
        });

        tests.Check("journal continues rollback and retries a failed restore", () => {
            using var fixture = new Fixture();
            using var journal = fixture.Open();
            journal.Apply("fake", First, "applied", "owner");
            journal.Apply("fake", Second, "applied", "owner");
            fixture.Actuator.AfterWrite = target => {
                if (target == Second) fixture.Actuator.Values[Second] = "applied";
            };
            Throws<AggregateException>(journal.RestoreAll);
            Equal(JournalState.Reverted, journal.Entries[0].State);
            Equal(JournalState.Applied, journal.Entries[1].State);
            fixture.Actuator.AfterWrite = null;
            journal.RestoreAll();
            Equal("original", fixture.Actuator.Values[Second]);
            Equal(JournalState.Reverted, journal.Entries[1].State);
        });

        tests.Check("journal reopens after interruption during restore", () => {
            using var fixture = new Fixture();
            using (var journal = fixture.Open())
            {
                journal.Apply("fake", First, "applied", "owner");
                fixture.Actuator.AfterWrite = _ => throw new IOException("interrupted before restore verification");
                Throws<AggregateException>(journal.RestoreAll);
            }
            using var reopened = fixture.Open();
            reopened.Reconcile();
            Equal(JournalState.Reverted, reopened.Entries.Single().State);
            Equal("original", fixture.Actuator.Values[First]);
            Equal(2, fixture.Actuator.Writes.Count);
        });

        tests.Check("journal rejects a corrupt or unsupported record", () => {
            using var fixture = new Fixture();
            File.WriteAllText(fixture.Path, "{");
            Throws<JsonException>(() => { using var journal = fixture.Open(); });
            File.WriteAllText(fixture.Path, """{"schemaVersion":2,"entries":[]}""");
            Throws<InvalidDataException>(() => { using var journal = fixture.Open(); });
            Equal(0, fixture.Actuator.Writes.Count);
        });
    }

    private sealed class Fixture : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("adaptiveos-journal-");
        public string Path => System.IO.Path.Combine(directory.FullName, "journal.json");
        public FakeActuator Actuator { get; } = new();

        public ChangeJournal Open() => new(Path, new Dictionary<string, IJournalActuator>
        {
            ["fake"] = Actuator,
            ["other"] = Actuator,
        });

        public void Dispose() => directory.Delete(recursive: true);
    }

    private sealed class FakeActuator : IJournalActuator
    {
        public Dictionary<JournalTarget, string> Values { get; } = new() { [First] = "original", [Second] = "original" };
        public List<(JournalTarget, string)> Writes { get; } = [];
        public Action<JournalTarget>? BeforeRead { get; set; }
        public Action<JournalTarget>? BeforeWrite { get; set; }
        public Action<JournalTarget>? AfterWrite { get; set; }

        public string? Read(JournalTarget target)
        {
            BeforeRead?.Invoke(target);
            return Values.GetValueOrDefault(target);
        }

        public void Write(JournalTarget target, string value)
        {
            BeforeWrite?.Invoke(target);
            Values[target] = value;
            Writes.Add((target, value));
            AfterWrite?.Invoke(target);
        }
    }
}
