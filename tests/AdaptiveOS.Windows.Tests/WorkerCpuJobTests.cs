// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Globalization;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

internal static class WorkerCpuJobTests
{
    internal static int Worker()
    {
        using var self = Process.GetCurrentProcess();
        Console.WriteLine("ready");
        while (Console.In.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult() == "measure")
        {
            var baseline = self.TotalProcessorTime;
            long start = Stopwatch.GetTimestamp();
            while (Stopwatch.GetElapsedTime(start).TotalSeconds < 1.5) Thread.SpinWait(1024);
            var elapsed = Stopwatch.GetElapsedTime(start);
            double percent = 100 * (self.TotalProcessorTime - baseline) / elapsed;
            Console.WriteLine(percent.ToString("F2", CultureInfo.InvariantCulture));
        }
        return 0;
    }

    internal static void Run(TestRunner tests)
    {
        tests.Check("job CPU hard cap applies and restores on a controlled child", () =>
        {
            using var job = new WorkerCpuJob();
            var info = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true
            };
            if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                info.ArgumentList.Add(typeof(WorkerCpuJobTests).Assembly.Location);
            info.ArgumentList.Add("--cpu-job-worker");
            using var worker = Process.Start(info)!;
            try
            {
                Equal("ready", Read(worker));
                Throws<InvalidOperationException>(() => job.SettingsForWorker(worker.SafeHandle));
                job.AttachWorker(worker.SafeHandle);
                var settings = job.SettingsForWorker(worker.SafeHandle);
                var dir = Directory.CreateTempSubdirectory("adaptiveos-job-");
                try
                {
                    using var journal = new ChangeJournal(Path.Combine(dir.FullName, "journal.json"),
                        new Dictionary<string, IJournalActuator> { [WorkerCpuJob.Module] = job, [ProcessSettingsActuator.Module] = settings });
                    if (settings.WorkerAffinity is { } target)
                    {
                        nuint mask = unchecked((nuint)worker.ProcessorAffinity);
                        nuint narrowed = mask & (~mask + 1);
                        if (narrowed != mask)
                        {
                            string value = narrowed.ToString("X", CultureInfo.InvariantCulture);
                            Equal(JournalState.Applied, journal.Apply(ProcessSettingsActuator.Module, target, value, "test")?.State);
                            worker.Refresh();
                            Equal(narrowed, unchecked((nuint)worker.ProcessorAffinity));
                            journal.RestoreAll();
                            worker.Refresh();
                            Equal(mask, unchecked((nuint)worker.ProcessorAffinity));
                            Equal(JournalState.Reverted, journal.Entries.Last().State);
                            Console.WriteLine($"Job worker affinity {mask:X} -> {value} -> {worker.ProcessorAffinity:X}");
                        }
                    }
                    Equal("off", job.Read(job.Target));
                    double before = Measure(worker);
                    Equal(JournalState.Applied, journal.Apply(WorkerCpuJob.Module, job.Target, "100", "test")?.State);
                    Equal("100", job.Read(job.Target));
                    double capped = Measure(worker);
                    journal.RestoreAll();
                    Equal("off", job.Read(job.Target));
                    Equal(JournalState.Reverted, journal.Entries.Last().State);
                    double restored = Measure(worker);
                    Console.WriteLine(FormattableString.Invariant($"Job CPU off -> 1% -> off; one logical CPU: {before:F2}% / {capped:F2}% / {restored:F2}%"));
                    job.Dispose();
                    True(worker.WaitForExit(3000), "Worker outlived the final job handle.");
                }
                finally { dir.Delete(recursive: true); }
            }
            finally
            {
                worker.StandardInput.Close();
                if (!worker.WaitForExit(5000)) { worker.Kill(); worker.WaitForExit(); }
            }
        });
    }

    private static string Read(Process worker) =>
        worker.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult()
        ?? throw new IOException("Worker ended before returning a sample.");

    private static double Measure(Process worker)
    {
        worker.StandardInput.WriteLine("measure");
        return double.Parse(Read(worker), CultureInfo.InvariantCulture);
    }
}
