// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using AdaptiveOS.Platform;
using AdaptiveOS.Testing;
using static AdaptiveOS.Testing.TestRunner;

internal static class ProcessEventTests
{
    internal static void Schema(TestRunner t)
    {
        t.Check("process ETW creation offsets for supported event versions", () =>
        {
            foreach (byte version in new byte[] { 0, 1, 2 }) Equal(4, ProcessEventTrace.CreationOffset(1, version));
            foreach (byte version in new byte[] { 3, 4 }) Equal(12, ProcessEventTrace.CreationOffset(1, version));
            Equal(4, ProcessEventTrace.CreationOffset(2, 0));
            Equal(4, ProcessEventTrace.CreationOffset(2, 1));
            Equal(12, ProcessEventTrace.CreationOffset(2, 2));
            Equal(-1, ProcessEventTrace.CreationOffset(1, 5));
            Equal(-1, ProcessEventTrace.CreationOffset(2, 3));
        });
        t.Check("ETW loss triggers one replacement snapshot per counter change", () =>
        {
            var items = new List<ProcessTraceItem>();
            var delivery = new ProcessEventTrace.Delivery(items.Add);
            var self = items.Single().Processes!.Single(p => p.Pid == Environment.ProcessId);
            var stale = new ProcessTraceItem("stop", DateTimeOffset.UnixEpoch, self, null, null);
            delivery.CheckLoss(1, 0, 0);
            delivery.Publish(stale);
            delivery.CheckLoss(1, 0, 0);
            delivery.CheckLoss(1, 1, 0);
            delivery.CheckLoss(1, 1, 2);
            Equal("initial,loss,loss,loss", string.Join(",", items.Select(i => i.Reason)));
            True(items.All(i => i.Processes!.Contains(self)), "rescan missing current process");
            delivery.Publish(stale with { Utc = DateTimeOffset.UtcNow });
            Equal("stop", items.Last().Kind);
        });
    }

    internal static void Live(TestRunner t)
    {
        // The second run must be able to acquire the same session name after the first closes.
        foreach (int trial in new[] { 1, 2 })
        {
            t.Check($"live ETW child start and stop, run {trial}", () =>
            {
                ProcessInstance? child = null;
                var events = new List<string>();
                ProcessEventTrace.Run(TimeSpan.FromSeconds(4), CancellationToken.None, item =>
                {
                    if (item.Reason == "initial")
                    {
                        True(item.Processes!.Any(p => p.Pid == Environment.ProcessId), "self missing from snapshot");
                        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /q")
                        {
                            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                            RedirectStandardOutput = true
                        };
                        using var probe = Process.Start(info)!;
                        child = new((uint)probe.Id, probe.StartTime.ToUniversalTime());
                        probe.StandardInput.Close();
                        if (!probe.WaitForExit(3000)) { probe.Kill(); probe.WaitForExit(); throw new IOException("Probe timeout."); }
                    }
                    else if (child != null && item.Process == child) events.Add(item.Kind);
                });
                Equal("start,stop", string.Join(",", events));
            });
        }
    }
}
