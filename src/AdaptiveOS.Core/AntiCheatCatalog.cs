// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;

namespace AdaptiveOS.Core;

public static class AntiCheatCatalog
{
    private static readonly Dictionary<string, string[]> Families = Load();

    private static Dictionary<string, string[]> Load()
    {
        using var stream = typeof(AntiCheatCatalog).Assembly.GetManifestResourceStream("AdaptiveOS.anticheat.json")
            ?? throw new InvalidDataException("Missing anti-cheat catalog.");
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.GetProperty("families").Deserialize<Dictionary<string, string[]>>(CoreJson.Options)
            ?? throw new InvalidDataException("Empty anti-cheat catalog.");
    }

    public static string? FamilyForService(string name)
    {
        foreach (var (family, patterns) in Families)
            foreach (string pattern in patterns)
            {
                bool match = pattern.EndsWith('*')
                    ? name.AsSpan().StartsWith(pattern.AsSpan(0, pattern.Length - 1), StringComparison.OrdinalIgnoreCase)
                    : name.Equals(pattern, StringComparison.OrdinalIgnoreCase);
                if (match) return family;
            }
        return null;
    }
}
