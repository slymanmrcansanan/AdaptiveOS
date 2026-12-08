// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;
using AdaptiveOS.Service;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

internal static class BuildWorkerPriorityTests
{
    internal static void Run(TestRunner tests)
    {
        tests.Check("worker priority checks the installed image and exact instance before applying", () =>
        {
            var directory = Directory.CreateTempSubdirectory("adaptiveos-build-worker-");
            try
            {
                using var journal = new ChangeJournal(Path.Combine(directory.FullName, "journal.json"),
                    new Dictionary<string, IJournalActuator> { [ProcessSettingsActuator.Module] = new ProcessJournalRecovery() });
                string installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    @"Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe");
                string fixture = Path.Combine(AppContext.BaseDirectory, "CandidateBuild.proj");
                void WithWorker(ProcessStartInfo start, Action<Process, WorkerInstance> check)
                {
                    start.UseShellExecute = false;
                    start.CreateNoWindow = true;
                    using var process = Process.Start(start)!;
                    try { check(process, new(process.Id, process.StartTime.ToFileTimeUtc())); }
                    finally
                    {
                        if (!process.HasExited) process.Kill();
                        process.WaitForExit();
                    }
                }

                string copy = Path.Combine(directory.FullName, "MSBuild.exe");
                // The renamed sort utility waits for stdin so the rejected PID remains live throughout.
                File.Copy(Path.Combine(Environment.SystemDirectory, "sort.exe"), copy);
                WithWorker(new(copy) { RedirectStandardInput = true }, (process, identity) =>
                {
                    Equal("worker-image-unverified", BuildWorkerPriority.Lower(journal, identity).Error);
                    Equal(0, journal.Entries.Count);
                    True(!process.HasExited, "untrusted worker exited before the image check");
                });
                var build = new ProcessStartInfo(installed) { ArgumentList = { "-nologo", "-nr:false", fixture } };
                WithWorker(build, (process, identity) =>
                {
                    Equal("worker-unavailable", BuildWorkerPriority.Lower(journal,
                        identity with { CreatedFileTime = identity.CreatedFileTime - 1 }).Error);
                    process.PriorityClass = ProcessPriorityClass.Idle;
                    Equal("priority-not-applied", BuildWorkerPriority.Lower(journal, identity).Error);
                    process.Refresh();
                    Equal(ProcessPriorityClass.Idle, process.PriorityClass);
                    Equal(0, journal.Entries.Count);
                    process.PriorityClass = ProcessPriorityClass.Normal;
                    var change = BuildWorkerPriority.Lower(journal, identity);
                    Equal(null, change.Error);
                    process.Refresh();
                    Equal(ProcessPriorityClass.BelowNormal, process.PriorityClass);
                    Equal(null, BuildWorkerPriority.Lower(journal, identity).Error);
                    Equal(JournalState.Applied, journal.Entries.Single().State);
                    Equal(journal.Entries.Single().Id, change.WorkerPriority?.JournalEntryId);
                    journal.RestoreAll();
                    process.Refresh();
                    Equal(ProcessPriorityClass.Normal, process.PriorityClass);
                    Equal(JournalState.Reverted, journal.Entries.Single().State);
                    Console.WriteLine($"Installed MSBuild PID={identity.Pid} created={identity.CreatedFileTime}: Normal -> BelowNormal -> {process.PriorityClass}.");
                    var settings = new ProcessSettingsActuator(process.SafeHandle);
                    string? beforeEco = settings.Read(settings.EcoQos);
                    Equal(null, BuildWorkerPriority.Lower(journal, identity, automatic: true).Error);
                    Equal("BelowNormal", settings.Read(settings.PriorityClass));
                    Equal(beforeEco, settings.Read(settings.EcoQos));
                    Equal(settings.PriorityClass, journal.Entries.Single(e => e.Owner == BuildThrottlePolicy.Owner).Target);
                    journal.RestoreOwned(BuildThrottlePolicy.Owner, identity.JournalIdentity());
                    Equal("Normal", settings.Read(settings.PriorityClass));
                    Equal(beforeEco, settings.Read(settings.EcoQos));

                    var controller = new AutomaticBuildThrottle(Path.Combine(directory.FullName, "enabled"));
                    // A previous installation may have left a journaled EcoQoS change.
                    journal.Apply(ProcessSettingsActuator.Module, settings.EcoQos, "eco", BuildThrottlePolicy.Owner);
                    controller.ReleaseAll(journal);
                    Equal(beforeEco, settings.Read(settings.EcoQos));
                    controller.SetEnabled(journal, true);
                    var now = DateTimeOffset.UtcNow;
                    using var self = Process.GetCurrentProcess();
                    uint session = (uint)process.SessionId;
                    var desktop = new SessionState(session, self.Id, now, new((uint)self.Id, 0, false,
                        SessionPresence.Present, true));
                    ProcessReading[] live = [
                        new(self.Id, self.StartTime.ToUniversalTime(), "test.exe", 0, 0, 0) { SessionId = session },
                        new(process.Id, process.StartTime.ToUniversalTime(), "MSBuild.exe", 0, 0, 0) { SessionId = session }
                    ];
                    var window = new ProcessActivitySample(1, now, 15000,
                        [new(process.Id, live[1].StartedUtc, "MSBuild.exe", "ok", 15000, 100, 0, 0)]);
                    controller.Observe(journal, window, live, 90, [desktop]);
                    Equal(1, controller.Status.ActiveWorkers);
                    controller.OnForeground(journal, session, (uint)process.Id);
                    Equal(0, controller.Status.ActiveWorkers);
                    Equal("Normal", settings.Read(settings.PriorityClass));
                    controller.Observe(journal, window, live, 90, [desktop]);
                    controller.Observe(journal, window, live, 45, [desktop]);
                    Equal(beforeEco, settings.Read(settings.EcoQos));
                    Equal("Normal", settings.Read(settings.PriorityClass));
                    settings.Write(settings.EcoQos, "high");
                    try
                    {
                        controller.Observe(journal, window, live, 90, [desktop]);
                        Equal(1, controller.Status.ActiveWorkers);
                        Equal("BelowNormal", settings.Read(settings.PriorityClass));
                        Equal("high", settings.Read(settings.EcoQos));
                        settings.Write(settings.EcoQos, "eco");
                        controller.Observe(journal, window, live, 45, [desktop]);
                        Equal(0, controller.Status.ActiveWorkers);
                        Equal("Normal", settings.Read(settings.PriorityClass));
                        Equal("eco", settings.Read(settings.EcoQos));
                    }
                    finally { settings.Write(settings.EcoQos, beforeEco!); }
                    controller.Observe(journal, window, live, 90, [desktop]);
                    Equal(1, controller.Status.ActiveWorkers);
                    controller.SetEnabled(journal, false);
                    Equal("Normal", settings.Read(settings.PriorityClass));
                    Equal(beforeEco, settings.Read(settings.EcoQos));
                    controller.Observe(journal, window, live, 90, [desktop]);
                    Equal(0, controller.Status.ActiveWorkers);
                });
            }
            finally { directory.Delete(recursive: true); }
        });
    }
}
