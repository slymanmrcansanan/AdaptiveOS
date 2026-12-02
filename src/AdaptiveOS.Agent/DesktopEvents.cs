// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using AdaptiveOS.Core;

namespace AdaptiveOS.Agent;

internal sealed class DesktopEvents : IDisposable
{
    private const uint ForegroundEvent = 3, LocationEvent = 0x800B;
    private const int WmHotKey = 0x0312, WmPowerBroadcast = 0x0218, WmSessionChange = 0x02B1;
    private const int HotKeyId = 1, PowerSettingChange = 0x8013, ResumeAutomatic = 0x12;
    private static readonly Guid UserPresence = new("3c0f4548-c03f-4c4d-b9f2-237ede686376");

    private readonly HwndSource window;
    private readonly WinEventCallback callback;
    private readonly Action<bool> changed;
    private readonly Action restore;
    private nint foregroundHook, locationHook, presenceNotification;
    private bool sessionNotifications, unavailable;
    private SessionPresence presence = SessionPresence.Unknown;

    public DesktopEvents(Action<bool> changed, Action restore)
    {
        this.changed = changed;
        this.restore = restore;
        callback = OnWinEvent;
        window = new HwndSource(new HwndSourceParameters("AdaptiveOS desktop events") { WindowStyle = 0 });
        window.AddHook(OnMessage);
        try
        {
            foregroundHook = Hook(ForegroundEvent, 0);
            WatchForegroundLocation();
            presenceNotification = RegisterPowerSettingNotification(window.Handle, in UserPresence, 0);
            if (presenceNotification == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
            sessionNotifications = WTSRegisterSessionNotification(window.Handle, 0);
            if (!sessionNotifications) throw new Win32Exception(Marshal.GetLastPInvokeError());
            HotKeyRegistered = RegisterHotKey(window.Handle, HotKeyId, 0x4007, 'R'); // Ctrl+Alt+Shift, no repeat.
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool HotKeyRegistered { get; }

    public SessionObservation Sample()
    {
        var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        uint? idle = GetLastInputInfo(ref input) ? unchecked((uint)Environment.TickCount - input.Tick) : null;
        int shellState = SHQueryUserNotificationState(out int state) == 0 ? state : 0;
        if (unavailable || shellState == 1)
            return new(0, idle, false, SessionPresence.NotPresent, HotKeyRegistered);

        nint foreground = GetForegroundWindow();
        uint pid = 0;
        if (foreground != 0) GetWindowThreadProcessId(foreground, out pid);
        return new(pid, idle, pid != 0 && (shellState == 3 || CoversMonitor(foreground)),
            presence, HotKeyRegistered);
    }

    private static bool CoversMonitor(nint hwnd)
    {
        if (hwnd == GetShellWindow() || hwnd == GetDesktopWindow() || !IsWindowVisible(hwnd) || IsIconic(hwnd))
            return false;

        var monitor = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        nint display = MonitorFromWindow(hwnd, 0);
        if (display == 0 || !GetMonitorInfo(display, ref monitor)) return false;
        if (DwmGetWindowAttribute(hwnd, 9, out var frame, Marshal.SizeOf<Rect>()) != 0 &&
            !GetWindowRect(hwnd, out frame)) return false;
        Rect area = monitor.Monitor;
        return frame.Left <= area.Left && frame.Top <= area.Top &&
            frame.Right >= area.Right && frame.Bottom >= area.Bottom;
    }

    private nint Hook(uint eventType, uint thread)
    {
        nint hook = SetWinEventHook(eventType, eventType, 0, callback, 0, thread, 0);
        if (hook == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return hook;
    }

    private void WatchForegroundLocation()
    {
        if (locationHook != 0) UnhookWinEvent(locationHook);
        nint foreground = GetForegroundWindow();
        uint thread = foreground == 0 ? 0 : GetWindowThreadProcessId(foreground, out _);
        locationHook = thread == 0 ? 0 : SetWinEventHook(LocationEvent, LocationEvent, 0, callback, 0, thread, 0);
    }

    private void OnWinEvent(nint hook, uint eventType, nint hwnd, int objectId, int childId, uint thread, uint time)
    {
        if (eventType == ForegroundEvent)
        {
            WatchForegroundLocation();
            changed(true);
        }
        else if (hwnd != 0 && objectId == 0 && childId == 0 && hwnd == GetForegroundWindow())
        {
            changed(false);
        }
    }

    private nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam == HotKeyId)
        {
            handled = true;
            restore();
        }
        else if (message == WmPowerBroadcast)
        {
            if (wParam == PowerSettingChange && lParam != 0 &&
                Marshal.PtrToStructure<Guid>(lParam) == UserPresence && Marshal.ReadInt32(lParam, 16) == sizeof(uint))
            {
                presence = Marshal.ReadInt32(lParam, 20) switch
                {
                    0 => SessionPresence.Present,
                    1 => SessionPresence.NotPresent,
                    2 => SessionPresence.Inactive,
                    _ => SessionPresence.Unknown,
                };
                changed(true);
            }
            else if (wParam == ResumeAutomatic) changed(true);
        }
        else if (message == WmSessionChange)
        {
            switch (wParam.ToInt32())
            {
                case 2 or 4 or 6 or 7: // Console/remote disconnect, logoff, lock.
                    unavailable = true;
                    changed(true);
                    break;
                case 1 or 3 or 5 or 8: // Console/remote connect, logon, unlock.
                    unavailable = false;
                    presence = SessionPresence.Unknown;
                    changed(true);
                    break;
            }
        }
        return 0;
    }

    public void Dispose()
    {
        if (foregroundHook != 0) UnhookWinEvent(foregroundHook);
        if (locationHook != 0) UnhookWinEvent(locationHook);
        if (presenceNotification != 0) UnregisterPowerSettingNotification(presenceNotification);
        if (sessionNotifications) WTSUnRegisterSessionNotification(window.Handle);
        if (HotKeyRegistered) UnregisterHotKey(window.Handle, HotKeyId);
        window.Dispose();
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void WinEventCallback(nint hook, uint eventType, nint hwnd, int objectId, int childId,
        uint thread, uint time);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public uint Size, Tick; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public uint Size; public Rect Monitor, Work; public uint Flags; }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventCallback handler,
        uint process, uint thread, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(nint hook);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInput info);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetDesktopWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out Rect rect);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmGetWindowAttribute(nint hwnd, uint attribute, out Rect data, int size);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHQueryUserNotificationState(out int state);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint RegisterPowerSettingNotification(nint window, in Guid setting, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(nint registration);

    [DllImport("wtsapi32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSRegisterSessionNotification(nint window, uint flags);

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSUnRegisterSessionNotification(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint hwnd, int id);
}
