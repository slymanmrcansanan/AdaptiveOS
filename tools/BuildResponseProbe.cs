// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Loaded by Compare-BuildThrottle.ps1 in Windows PowerShell. Measures a UI dispatch and synchronous paint.
public sealed class BuildResponseProbe : IDisposable
{
    private readonly ManualResetEvent ready = new ManualResetEvent(false);
    private readonly Thread ui;
    private Form form;
    private Label label;
    private int sequence;

    public BuildResponseProbe()
    {
        ui = new Thread(delegate()
        {
            using (form = new Form())
            {
                form.Text = "AdaptiveOS · Derleme karşılaştırması";
                form.ClientSize = new Size(390, 92);
                form.ControlBox = false;
                label = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
                form.Controls.Add(label);
                form.Shown += delegate { ready.Set(); };
                Application.Run(form);
            }
        });
        ui.IsBackground = true;
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        if (!ready.WaitOne(10000)) throw new TimeoutException("Response probe window did not open.");
    }

    public double Ping(string phase)
    {
        var clock = Stopwatch.StartNew();
        form.Invoke((Action)delegate {
            label.Text = phase + Environment.NewLine + "Pencere yanıt örneği " + (++sequence);
            label.Refresh();
        });
        return clock.Elapsed.TotalMilliseconds;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottling { public uint Version, Control, State; }
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessInformation(IntPtr process, int info, ref PowerThrottling value, uint length);

    public static string EcoPolicy(Process child)
    {
        var power = new PowerThrottling { Version = 1 };
        if (!GetProcessInformation(child.Handle, 4, ref power, 12))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        if ((power.Control & 1) == 0) return "automatic";
        return (power.State & 1) != 0 ? "eco" : "high";
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    public bool IsForeground() { return (bool)form.Invoke((Func<bool>)(() => GetForegroundWindow() == form.Handle)); }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, UIntPtr wParam,
        IntPtr lParam, uint flags, uint timeout, out UIntPtr result);
    private IntPtr pinnedForeground;
    public void PinForeground() { pinnedForeground = GetForegroundWindow(); }
    public double PingForeground()
    {
        if (pinnedForeground == IntPtr.Zero || GetForegroundWindow() != pinnedForeground) return -1;
        var time = Stopwatch.StartNew();
        UIntPtr result;
        // WM_NULL asks the same foreground window's message thread to respond, without synthesizing input.
        if (SendMessageTimeoutW(pinnedForeground, 0, UIntPtr.Zero, IntPtr.Zero, 2, 100, out result) == IntPtr.Zero)
            return -2;
        return time.Elapsed.TotalMilliseconds;
    }

    public void Dispose()
    {
        if (ui.IsAlive) form.Invoke((Action)(() => form.Close()));
        ui.Join(5000);
        ready.Dispose();
    }
}
