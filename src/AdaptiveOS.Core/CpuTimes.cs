// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

/// <summary>Cumulative system CPU times in 100 ns units, as returned by GetSystemTimes.</summary>
public readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User)
{
    /// <summary>Busy share of the window to <paramref name="next"/>; kernel time includes idle time.</summary>
    public double? BusyPercent(CpuTimes next)
    {
        if (next.Idle < Idle || next.Kernel < Kernel || next.User < User)
            return null;
        ulong idle = next.Idle - Idle;
        ulong kernel = next.Kernel - Kernel;
        double total = (double)kernel + (next.User - User);
        if (total == 0 || idle > kernel)
            return null;
        return Math.Round(100 * (total - idle) / total, 2);
    }
}
