// SPDX-License-Identifier: GPL-3.0-or-later
using AdaptiveOS.Core;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

internal static class ProcessCandidateTests
{
    internal static void Run(TestRunner tests)
    {
        var start = DateTimeOffset.UnixEpoch;
        var now = start.AddMinutes(1);
        var session = new SessionState(7, 10, now, new(11, 0, false, SessionPresence.Present, true));
        ProcessReading Live(int pid, string? name = "csc.exe", uint sessionId = 7) =>
            new(pid, start, name, 0, 0, 0) { SessionId = sessionId };
        ProcessActivity Row(ProcessReading p, double cpu = 20) =>
            new(p.Pid, p.StartedUtc, p.Name, "ok", cpu, cpu / 150, 0, 0);

        tests.Check("priority request carries the exact PID and creation time", () =>
        {
            var worker = new WorkerInstance(256, 134407622376358899);
            Equal(worker, WorkerInstance.Decode(worker.Encode()));
            Equal(null, WorkerInstance.Decode(new byte[11]));
            Equal(null, WorkerInstance.Decode(new WorkerInstance(-1, 1).Encode()));
            Equal(null, WorkerInstance.Decode(new WorkerInstance(1, 0).Encode()));
        });

        tests.Check("candidate preview restricts session, foreground, instance, image and measured CPU", () =>
        {
            ProcessReading[] live = [Live(10), Live(11), Live(12, "MSBUILD.EXE"), Live(13, "vbc.exe"),
                Live(14, sessionId: 0), Live(15, sessionId: 9), Live(16, "vgc.exe"), Live(17, "game.exe"),
                Live(18, "dotnet.exe"), Live(19, null), Live(20), Live(21), Live(22), Live(23), Live(24)];
            var rows = live.Select(p => p.Pid switch
            {
                13 => Row(p, 50),
                20 => Row(p) with { StartedUtc = start.AddTicks(-1) },
                21 => Row(p) with { Name = "other.exe" },
                22 => Row(p) with { Status = "invalid-delta" },
                23 => Row(p) with { Status = "no-baseline", CpuMs = null },
                24 => Row(p, 0),
                _ => Row(p),
            });
            var sample = new ProcessActivitySample(1, now, 15000, [.. rows, Row(Live(25))]);
            var preview = ProcessCandidatePreview.Select(session, sample, live, now).Candidates!;
            Equal("13,12", string.Join(",", preview.Processes.Select(p => p.Pid)));
            Equal(now, preview.Utc);
            Equal(session.SessionId, preview.SessionId);
            Equal(11u, preview.ForegroundProcessId);
        });

        tests.Check("candidate preview distinguishes unavailable evidence from an empty result", () =>
        {
            var foreground = Live(11);
            var sample = new ProcessActivitySample(1, now, 15000, []);
            Equal(0, ProcessCandidatePreview.Select(session, sample, [foreground], now).Candidates!.Processes.Count);
            foreach (var current in new ProcessReading[][] { [], [Live(11, sessionId: 8)],
                [foreground with { StartedUtc = session.ObservedUtc.AddTicks(1) }] })
                Equal("foreground-unavailable", ProcessCandidatePreview.Select(session, sample, current, now).Error);
            foreach (var unavailable in new ProcessActivitySample?[] { null, sample with { Utc = now.AddSeconds(-31) },
                sample with { Utc = now.AddSeconds(1) }, sample with { WindowMs = 60_000 } })
                Equal("sample-unavailable", ProcessCandidatePreview.Select(session, unavailable, [foreground], now).Error);
        });

        tests.Check("candidate preview orders ties by PID before limiting the reply", () =>
        {
            var workers = Enumerable.Range(30, 12).Reverse().Select(i => Live(i)).ToArray();
            var sample = new ProcessActivitySample(1, now, 15000, workers.Select(p => Row(p)).ToArray());
            var result = ProcessCandidatePreview.Select(session, sample, [Live(11), .. workers], now);
            True(result.Candidates!.Processes.Select(p => p.Pid).SequenceEqual(Enumerable.Range(30, 10)),
                "unstable or unbounded candidate order");
        });
    }
}
