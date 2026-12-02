// SPDX-License-Identifier: GPL-3.0-or-later
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace AdaptiveOS;

internal sealed record PlanSnapshot(int SchemaVersion, string Scope, DateTimeOffset CapturedUtc, Guid OriginalScheme)
{
    internal static string CurrentScope()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        using var identity = WindowsIdentity.GetCurrent();
        if (key?.GetValue("MachineGuid") is not string machine || identity.User is not { } user)
            throw new InvalidDataException("Cannot identify the local snapshot scope.");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(machine + "/" + user.Value)));
    }

    internal void SaveNew(string path)
    {
        string target = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                JsonSerializer.Serialize(stream, this, Program.Json);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, target, overwrite: false);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    internal static PlanSnapshot Load(string path, string expectedScope)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length is 0 or > 4096) throw new InvalidDataException("Invalid snapshot length.");
        var item = JsonSerializer.Deserialize<PlanSnapshot>(stream, Program.Json);
        if (item is null || item.SchemaVersion != 1 || item.OriginalScheme == Guid.Empty ||
            item.CapturedUtc == default || item.Scope != expectedScope)
            throw new InvalidDataException("Invalid snapshot or different machine/user.");
        return item;
    }

    internal string CheckRollback(Guid current, Guid expectedApplied)
    {
        if (current == OriginalScheme) return "already-original";
        return current == expectedApplied ? "would-restore-original" : "conflict";
    }
}
