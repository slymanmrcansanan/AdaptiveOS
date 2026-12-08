// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public sealed record ProcessCandidatePreview(DateTimeOffset Utc, double WindowMs, uint SessionId,
    uint ForegroundProcessId, IReadOnlyList<ProcessActivity> Processes)
{
    // An executable name is sufficient for a read-only preview, never for authorizing a write.
    private static readonly HashSet<string> BuildWorkers = new(StringComparer.OrdinalIgnoreCase)
        { "MSBuild.exe", "VBCSCompiler.exe", "csc.exe", "vbc.exe" };

    public static ServiceResponse Select(SessionState session, ProcessActivitySample? sample,
        IReadOnlyList<ProcessReading> current, DateTimeOffset now)
    {
        uint foreground = session.Observation.ForegroundProcessId;
        if (session.SessionId == 0 || foreground == 0 || !current.Any(p => p.Pid == foreground &&
            p.SessionId == session.SessionId && p.StartedUtc <= session.ObservedUtc))
            return new("foreground-unavailable");

        // Two service sampling intervals bound both the age and the duration (e.g. after resume).
        if (sample is null || sample.Utc > now || now - sample.Utc > TimeSpan.FromSeconds(30) ||
            sample.WindowMs is <= 0 or > 30_000)
            return new("sample-unavailable");

        var live = current.Where(p => p.SessionId == session.SessionId && p.Pid > 0 &&
            p.Pid != foreground && p.Pid != session.AgentProcessId && p.Name != null && BuildWorkers.Contains(p.Name))
            .ToDictionary(p => (p.Pid, p.StartedUtc));
        var selected = sample.Processes.Where(p => p.Status == "ok" && p.CpuMs > 0 &&
            live.TryGetValue((p.Pid, p.StartedUtc), out var match) &&
            string.Equals(p.Name, match.Name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.CpuMs).ThenBy(p => p.Pid).Take(10).ToArray();
        return new(null, Candidates: new(sample.Utc, sample.WindowMs, session.SessionId, foreground, selected));
    }
}
