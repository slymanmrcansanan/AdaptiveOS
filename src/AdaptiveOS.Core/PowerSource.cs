// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public static class PowerSource
{
    /// <summary>Decodes SYSTEM_POWER_STATUS fields into an AC state and a battery percentage.</summary>
    public static (string Source, int? Percent) Decode(byte line, byte flags, byte charge)
    {
        string source = line switch { 0 => "offline", 1 => "online", _ => "unknown" };
        return (source, flags != 128 && charge <= 100 ? charge : null);
    }
}
