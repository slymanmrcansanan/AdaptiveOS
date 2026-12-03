// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Text.Json.Nodes;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;
using AdaptiveOS.Service;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

internal static class ProcessRecoveryTests
{
    private static ChangeJournal Open(string path, IJournalActuator actuator) =>
        new(path, new Dictionary<string, IJournalActuator> { [ProcessSettingsActuator.Module] = actuator });

    internal static int Recover(string path)
    {
        using var journal = ServiceRuntime.OpenJournal(path);
        if (journal.Entries.Single().Module != ProcessSettingsActuator.Module)
            throw new InvalidDataException("Expected a process recovery fixture.");
        journal.Reconcile();
        journal.RestoreAll();
        Console.WriteLine(journal.Entries.Single().State);
        return 0;
    }

    internal static void Run(TestRunner tests)
    {
        tests.Check("fresh process restores persisted priority and respects external changes", () =>
        {
            using var self = Process.GetCurrentProcess();
            var settings = new ProcessSettingsActuator(self.SafeHandle);
            var original = self.PriorityClass;
            var requested = original == ProcessPriorityClass.BelowNormal ? ProcessPriorityClass.Idle : ProcessPriorityClass.BelowNormal;
            var dir = Directory.CreateTempSubdirectory("adaptiveos-recover-");
            try
            {
                string path = Path.Combine(dir.FullName, "journal.json");
                using (var journal = Open(path, settings))
                    Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, settings.PriorityClass,
                        requested.ToString(), "test")?.State);
                Equal("Reverted", RunRecovery(path));
                self.Refresh();
                Equal(original, self.PriorityClass);

                var cpu = WindowsCpuSets.ReadTopology(self.SafeHandle).First(p => !p.RealTime && (!p.Allocated || p.AllocatedToProcess));
                string cpuId = cpu.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
                foreach (var target in new[] { settings.MemoryPriority, settings.IoPriority, settings.EcoQos, settings.CpuSets })
                {
                    string value = settings.Read(target)!;
                    string changed = target.Kind switch
                    {
                        "process-memory-priority" => value == "3" ? "2" : "3",
                        "process-io-priority" => value == "low" ? "very-low" : "low",
                        "process-default-cpu-sets" => value == cpuId ? "default" : cpuId,
                        _ => value == "eco" ? "automatic" : "eco"
                    };
                    string settingPath = Path.Combine(dir.FullName, target.Kind + ".json");
                    using (var journal = Open(settingPath, settings))
                        Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, target, changed, "test")?.State);
                    Equal("Reverted", RunRecovery(settingPath));
                    Equal(value, settings.Read(target));
                }

                string conflict = Path.Combine(dir.FullName, "conflict.json");
                using (var journal = Open(conflict, settings))
                    Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, settings.PriorityClass,
                        requested.ToString(), "test")?.State);
                self.PriorityClass = new[] { ProcessPriorityClass.Normal, ProcessPriorityClass.BelowNormal, ProcessPriorityClass.Idle }
                    .First(c => c != original && c != requested);
                var external = self.PriorityClass;
                Equal("Conflict", RunRecovery(conflict));
                self.Refresh();
                Equal(external, self.PriorityClass);
            }
            finally { self.PriorityClass = original; dir.Delete(recursive: true); }
        });
        tests.Check("recovery retires an exited process and a reused PID", () =>
        {
            var dir = Directory.CreateTempSubdirectory("adaptiveos-retired-");
            try
            {
                using var child = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /q")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true })!;
                string path = Path.Combine(dir.FullName, "journal.json");
                try
                {
                    var settings = new ProcessSettingsActuator(child.SafeHandle);
                    string original = settings.Read(settings.PriorityClass)!;
                    using var journal = Open(path, settings);
                    Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, settings.PriorityClass,
                        original == "BelowNormal" ? "Idle" : "BelowNormal", "test")?.State);
                }
                finally
                {
                    child.StandardInput.Close();
                    if (!child.WaitForExit(3000)) { child.Kill(); child.WaitForExit(); }
                }
                using var self = Process.GetCurrentProcess();
                var recovery = new ProcessJournalRecovery();
                var priority = self.PriorityClass;
                var stale = new JournalTarget("process-priority", FormattableString.Invariant($"{self.Id}/{self.StartTime.ToFileTimeUtc() - 1}"));
                var fixture = JsonNode.Parse(File.ReadAllText(path))!;
                var entry = fixture["entries"]![0]!;
                entry["target"]!["identity"] = stale.Identity;
                entry["applied"] = priority.ToString();
                entry["original"] = priority == ProcessPriorityClass.Idle ? "BelowNormal" : "Idle";
                string reused = Path.Combine(dir.FullName, "reused.json");
                File.WriteAllText(reused, fixture.ToJsonString());
                Equal("Reverted", RunRecovery(path));
                Equal("Reverted", RunRecovery(reused));
                Equal<string?>(null, recovery.Read(stale));
                recovery.Write(stale, priority == ProcessPriorityClass.Idle ? "BelowNormal" : "Idle");
                self.Refresh();
                Equal(priority, self.PriorityClass);
                Throws<InvalidDataException>(() => recovery.Read(stale with { Identity = "bad" }));
            }
            finally { dir.Delete(recursive: true); }
        });
    }

    private static string RunRecovery(string path)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(typeof(ProcessRecoveryTests).Assembly.Location);
        info.ArgumentList.Add("--recover-test-journal");
        info.ArgumentList.Add(path);
        using var helper = Process.Start(info)!;
        if (!helper.WaitForExit(10000)) { helper.Kill(); helper.WaitForExit(); throw new IOException("Recovery timeout."); }
        Equal(0, helper.ExitCode);
        return helper.StandardOutput.ReadToEnd().Trim();
    }
}
