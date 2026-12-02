// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public enum JournalState { Pending, Applied, Reverted, Conflict, Failed }

/// <summary>A canonical resource kind and identity, including any setting or instance qualifiers.</summary>
public sealed record JournalTarget(string Kind, string Identity);

public sealed record JournalEntry(Guid Id, string Module, JournalTarget Target, string Original,
    string Applied, string Owner, DateTimeOffset Utc, JournalState State);

public interface IJournalActuator
{
    /// <summary>Returns a canonical value, or null if the specific target no longer exists.</summary>
    string? Read(JournalTarget target);

    /// <summary>Sets an exact value for this target, including when restoring an earlier value.</summary>
    void Write(JournalTarget target, string value);
}
