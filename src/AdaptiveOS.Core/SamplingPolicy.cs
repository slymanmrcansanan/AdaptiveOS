// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public static class SamplingPolicy
{
    /// <summary>1 s under load on AC, 5 s otherwise, with a 20–40 % hysteresis band.</summary>
    public static int NextIntervalMs(double? busy, string source, int lastInterval)
    {
        if (busy is null || source != "online") return 5000;
        if (busy >= 40) return 1000;
        if (busy <= 20) return 5000;
        return lastInterval;
    }
}
