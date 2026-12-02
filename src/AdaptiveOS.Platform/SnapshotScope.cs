// SPDX-License-Identifier: GPL-3.0-or-later
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace AdaptiveOS.Platform;

public static class SnapshotScope
{
    /// <summary>SHA-256 of MachineGuid and the current user SID, so a snapshot cannot cross machines or users.</summary>
    public static string Current()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        using var identity = WindowsIdentity.GetCurrent();
        if (key?.GetValue("MachineGuid") is not string machine || identity.User is not { } user)
            throw new InvalidDataException("Cannot identify the local snapshot scope.");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(machine + "/" + user.Value)));
    }
}
