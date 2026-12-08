// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

/// <summary>One full history interval of contention enters the policy; lower exit thresholds prevent chatter.</summary>
public static class BuildThrottlePolicy
{
    public const string Owner = "automatic-background-build";

    public static bool ShouldThrottle(double? systemCpu, double? workerCpu, double windowMs, bool owned)
    {
        // Worker CPU is a percentage of one logical processor. System CPU spans the whole machine.
        if (windowMs is not (>= 14000 and <= 30000) || systemCpu is not (>= 0 and <= 100)) return false;
        return owned ? systemCpu >= 55 && workerCpu >= 20 : systemCpu >= 75 && workerCpu >= 65;
    }
}
