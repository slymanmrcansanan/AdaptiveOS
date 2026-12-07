// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;

namespace AdaptiveOS.Platform;

internal static class InstalledPrograms
{
    private static dynamic Folder(string location)
    {
        var shellType = Type.GetTypeFromCLSID(new Guid("13709620-C279-11CE-A49E-444553540000"), throwOnError: true)!;
        dynamic shell = Activator.CreateInstance(shellType)!;
        return shell.NameSpace(location) ?? throw new InvalidOperationException("Windows uygulama klasörü açılamadı.");
    }

    internal static void ShowApp(string appId)
    {
        object? item = Folder("shell:AppsFolder").ParseName(appId);
        if (item == null) throw new InvalidOperationException("Uygulama kaydı değişti. Listeyi yenileyin.");
        SelectItem(item);
    }

    // Windows owns the uninstall interaction after navigation to the selected item.
    private static void SelectItem(object item)
    {
        Marshal.ThrowExceptionForHR(SHGetIDListFromObject(item, out var pidl));
        try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(pidl, 0, IntPtr.Zero, 0)); }
        finally { Marshal.FreeCoTaskMem(pidl); }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetIDListFromObject([MarshalAs(UnmanagedType.IUnknown)] object item, out IntPtr pidl);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHOpenFolderAndSelectItems(IntPtr pidl, uint count, IntPtr children, uint flags);
}
