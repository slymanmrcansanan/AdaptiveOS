// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AdaptiveOS.Core;

/// <summary>Serializes reversible actuator changes and records their original values before writing.</summary>
public sealed class ChangeJournal : IDisposable
{
    private const int SchemaVersion = 1;
    private static readonly JsonSerializerOptions Json = new(CoreJson.Options)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter<JournalState>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly object gate = new();
    private readonly string path;
    private readonly FileStream ownership;
    private readonly Dictionary<string, IJournalActuator> actuators;
    private List<JournalEntry> entries;
    private bool disposed;

    public ChangeJournal(string path, IReadOnlyDictionary<string, IJournalActuator> actuators)
    {
        this.path = Path.GetFullPath(path);
        this.actuators = new(actuators, StringComparer.Ordinal);
        // Keep the lock file in place so every coordinator opens the same file, even after a restart.
        ownership = new FileStream(this.path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try { entries = Load(); }
        catch { ownership.Dispose(); throw; }
    }

    public IReadOnlyList<JournalEntry> Entries
    {
        get
        {
            lock (gate)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                return entries.ToArray();
            }
        }
    }

    /// <summary>Returns null when the target already has the value and the journal has no ownership.</summary>
    public JournalEntry? Apply(string module, JournalTarget target, string value, string owner,
        string? expectedOriginal = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(target.Kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(target.Identity);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);

        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var actuator = actuators[module];
            int index = entries.FindIndex(entry => entry.Target == target && IsActive(entry));
            if (index >= 0)
            {
                var existing = entries[index];
                if (existing.State == JournalState.Applied && existing.Module == module &&
                    existing.Owner == owner && existing.Applied == value)
                    return Reconcile(index, existing, actuator);

                throw new InvalidOperationException("The resource has an active journal entry.");
            }

            string original = actuator.Read(target) ?? throw new InvalidOperationException("The resource is unavailable.");
            if (original == value) return null;
            if (expectedOriginal != null && original != expectedOriginal)
                throw new InvalidOperationException("The original value does not match the requested transition.");

            index = entries.Count;
            var pending = new JournalEntry(Guid.NewGuid(), module, target, original, value, owner,
                DateTimeOffset.UtcNow, JournalState.Pending);
            Commit(index, pending);

            string? beforeWrite = actuator.Read(target);
            if (beforeWrite != original)
                return SetState(index, pending, beforeWrite is null ? JournalState.Reverted : JournalState.Conflict);

            actuator.Write(target, value);
            string? current = actuator.Read(target);
            var state = current is null ? JournalState.Reverted : current == value ? JournalState.Applied
                : current == original ? JournalState.Failed : JournalState.Conflict;
            return SetState(index, pending, state);
        }
    }

    /// <summary>Repairs the recorded state after interruption by observing resources without writing them.</summary>
    public void Reconcile()
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            for (int index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                if (IsActive(entry)) Reconcile(index, entry, actuators[entry.Module]);
            }
        }
    }

    public void RestoreAll() => RestoreMatching(null, null);

    public void RestoreOwned(string owner, string? identity = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        RestoreMatching(owner, identity);
    }

    private void RestoreMatching(string? owner, string? identity)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var failures = new List<Exception>();
            for (int index = entries.Count - 1; index >= 0; index--)
            {
                var entry = entries[index];
                if (!IsActive(entry) || (owner != null && entry.Owner != owner) ||
                    (identity != null && entry.Target.Identity != identity)) continue;
                try { Restore(index, entry); }
                catch (Exception error) { failures.Add(error); }
            }
            if (failures.Count > 0) throw new AggregateException("Some journal entries could not be restored.", failures);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            ownership.Dispose();
        }
    }

    private static bool IsActive(JournalEntry entry) => entry.State is JournalState.Pending or JournalState.Applied;

    private JournalEntry Reconcile(int index, JournalEntry entry, IJournalActuator actuator)
    {
        string? current = actuator.Read(entry.Target);
        var state = current == entry.Applied ? JournalState.Applied
            : current is null || current == entry.Original ? JournalState.Reverted : JournalState.Conflict;
        return SetState(index, entry, state);
    }

    private void Restore(int index, JournalEntry entry)
    {
        var actuator = actuators[entry.Module];
        string? current = actuator.Read(entry.Target);
        if (current == entry.Applied)
        {
            actuator.Write(entry.Target, entry.Original);
            current = actuator.Read(entry.Target);
            if (current == entry.Applied)
                throw new IOException($"Restore verification failed for {entry.Target}.");
        }

        SetState(index, entry, current is null || current == entry.Original ? JournalState.Reverted : JournalState.Conflict);
    }

    private JournalEntry SetState(int index, JournalEntry entry, JournalState state)
    {
        if (entry.State == state) return entry;
        var updated = entry with { State = state };
        Commit(index, updated);
        return updated;
    }

    private List<JournalEntry> Load()
    {
        FileStream input;
        try { input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (FileNotFoundException) { return []; }

        using (input)
        {
            var document = JsonSerializer.Deserialize<JournalDocument>(input, Json);
            if (document is null || document.SchemaVersion != SchemaVersion)
                throw new InvalidDataException("Unsupported journal format.");

            var ids = new HashSet<Guid>();
            var owned = new HashSet<JournalTarget>();
            foreach (var entry in document.Entries)
            {
                if (entry is null || entry.Id == Guid.Empty || !ids.Add(entry.Id) || entry.Utc == default ||
                    string.IsNullOrWhiteSpace(entry.Module) || string.IsNullOrWhiteSpace(entry.Owner) ||
                    string.IsNullOrWhiteSpace(entry.Target.Kind) || string.IsNullOrWhiteSpace(entry.Target.Identity) ||
                    entry.Original == entry.Applied || (IsActive(entry) && !owned.Add(entry.Target)))
                    throw new InvalidDataException("Invalid journal entry or duplicate resource owner.");
            }
            return document.Entries;
        }
    }

    private void Commit(int index, JournalEntry entry)
    {
        var next = new List<JournalEntry>(entries);
        if (index == next.Count) next.Add(entry);
        else next[index] = entry;

        string temporary = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                JsonSerializer.Serialize(output, new JournalDocument(SchemaVersion, next), Json);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
        entries = next;
    }

    private sealed record JournalDocument(int SchemaVersion, List<JournalEntry> Entries);
}
