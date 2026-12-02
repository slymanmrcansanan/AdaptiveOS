// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;

namespace AdaptiveOS;

internal sealed class PowerNotifications : IDisposable
{
    // One monitor per CLI process. The native callback can run on a Windows thread.
    private static readonly AutoResetEvent Changed = new(false);
    private static readonly PowerCallback Callback = OnChange;
    private nint registration;
    internal uint ErrorCode { get; }
    internal WaitHandle Signal => Changed;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint PowerCallback(nint context, uint type, nint setting);

    [StructLayout(LayoutKind.Sequential)]
    private struct Subscription { internal nint Callback, Context; }

    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerSettingRegisterNotification(in Guid setting, uint flags,
        in Subscription recipient, out nint handle);

    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerSettingUnregisterNotification(nint handle);

    internal PowerNotifications()
    {
        var acDcSource = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
        var recipient = new Subscription { Callback = Marshal.GetFunctionPointerForDelegate(Callback) };
        ErrorCode = PowerSettingRegisterNotification(acDcSource, 2, recipient, out var handle);
        if (ErrorCode == 0) registration = handle;
    }

    private static uint OnChange(nint context, uint type, nint setting)
    {
        Changed.Set();
        return 0;
    }

    public void Dispose()
    {
        if (registration == 0) return;
        uint error = PowerSettingUnregisterNotification(registration);
        if (error != 0) Console.Error.WriteLine($"PowerSettingUnregisterNotification: {error}");
        registration = 0;
    }
}
