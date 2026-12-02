// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;

namespace AdaptiveOS.Core;

/// <summary>
/// Original active power scheme, bound to a machine/user scope. The scope string is computed by the
/// platform layer; this type only persists and compares it.
/// </summary>
public sealed record PlanSnapshot(int SchemaVersion, string Scope, DateTimeOffset CapturedUtc, Guid OriginalScheme)
{
    public void SaveNew(string path)
    {
        string target = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                JsonSerializer.Serialize(stream, this, CoreJson.Options);
                stream.Flush(flushToDisk: true);
            }
            PublishNew(temporary, target);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private static void PublishNew(string temporary, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            File.Move(temporary, target, overwrite: false);
            return;
        }

        // Unix File.Move can check for an absent target and then rename over another writer's file.
        // A single per-user mutex also covers different path spellings that refer to the same file.
        using var publication = new Mutex(false, "AdaptiveOS.PlanSnapshot.Publish",
            new NamedWaitHandleOptions { CurrentSessionOnly = false });
        try { publication.WaitOne(); }
        catch (AbandonedMutexException) { /* Ownership was granted. File.Move checks the target again. */ }

        try { File.Move(temporary, target, overwrite: false); }
        finally { publication.ReleaseMutex(); }
    }

    public static PlanSnapshot Load(string path, string expectedScope)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length is 0 or > 4096) throw new InvalidDataException("Invalid snapshot length.");
        var item = JsonSerializer.Deserialize<PlanSnapshot>(stream, CoreJson.Options);
        if (item is null || item.SchemaVersion != 1 || item.OriginalScheme == Guid.Empty ||
            item.CapturedUtc == default || item.Scope != expectedScope)
            throw new InvalidDataException("Invalid snapshot or different machine/user.");
        return item;
    }

    public string CheckRollback(Guid current, Guid expectedApplied)
    {
        if (current == OriginalScheme) return "already-original";
        return current == expectedApplied ? "would-restore-original" : "conflict";
    }
}
