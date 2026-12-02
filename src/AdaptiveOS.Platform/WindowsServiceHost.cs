// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AdaptiveOS.Platform;

/// <summary>Runs a single own-process Windows service through its SCM dispatcher.</summary>
public sealed class WindowsServiceHost(string name, Action<Action, CancellationToken> run)
{
    private const uint OwnProcess = 0x10;
    private const uint Stopped = 1, StartPending = 2, StopPending = 3, Running = 4;
    private const uint AcceptStopAndShutdown = 0x5;
    private const uint StopControl = 1, InterrogateControl = 4, ShutdownControl = 5;
    private const uint NotImplemented = 120, ServiceFailure = 1064;
    private readonly object gate = new();
    private CancellationTokenSource? stop;
    private nint statusHandle;
    private uint state;
    private int exitCode;

    public int Run()
    {
        ServiceMainCallback main = ServiceMain;
        ServiceTableEntry[] table = [new(name, Marshal.GetFunctionPointerForDelegate(main)), new(null, 0)];
        bool dispatched = StartServiceCtrlDispatcher(table);
        int error = Marshal.GetLastPInvokeError();
        GC.KeepAlive(main);
        if (!dispatched) throw new Win32Exception(error);
        return exitCode;
    }

    private void ServiceMain(uint argumentCount, nint arguments)
    {
        using var stopping = new CancellationTokenSource();
        HandlerCallback handler = HandleControl;
        try
        {
            statusHandle = RegisterServiceCtrlHandlerEx(name, handler, 0);
            if (statusHandle == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
            lock (gate)
            {
                stop = stopping;
                RequireStatus(StartPending);
            }

            run(() =>
            {
                lock (gate) RequireStatus(Running);
            }, stopping.Token);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            exitCode = 1;
            // Once running, sudden failure must use the same SCM recovery path as termination.
            if (state == Running) Environment.Exit(exitCode);
        }
        finally
        {
            lock (gate)
            {
                stop = null;
                if (statusHandle != 0)
                {
                    uint result = Publish(Stopped, exitCode == 0 ? 0 : ServiceFailure);
                    if (result != 0) Console.Error.WriteLine($"SetServiceStatus: {result}");
                }
            }
            GC.KeepAlive(handler);
        }
    }

    private uint HandleControl(uint control, uint eventType, nint data, nint context)
    {
        lock (gate)
        {
            if (control == InterrogateControl) return 0;
            if (control is not (StopControl or ShutdownControl)) return NotImplemented;
            if (state == Running && stop is not null)
            {
                uint result = Publish(StopPending);
                if (result != 0) return result;
                _ = stop.CancelAsync();
            }
            return 0;
        }
    }

    private void RequireStatus(uint next)
    {
        uint result = Publish(next);
        if (result != 0) throw new Win32Exception((int)result);
    }

    private uint Publish(uint next, uint error = 0)
    {
        bool pending = next is StartPending or StopPending;
        var status = new ServiceStatus
        {
            ServiceType = OwnProcess,
            CurrentState = next,
            ControlsAccepted = next == Running ? AcceptStopAndShutdown : 0,
            Win32ExitCode = error,
            CheckPoint = pending ? 1u : 0,
            WaitHint = pending ? 30_000u : 0,
        };
        if (!SetServiceStatus(statusHandle, in status)) return (uint)Marshal.GetLastPInvokeError();
        state = next;
        return 0;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void ServiceMainCallback(uint argumentCount, nint arguments);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint HandlerCallback(uint control, uint eventType, nint data, nint context);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private readonly struct ServiceTableEntry(string? name, nint callback)
    {
        public readonly string? Name = name;
        public readonly nint Callback = callback;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        internal uint ServiceType, CurrentState, ControlsAccepted, Win32ExitCode,
            ServiceSpecificExitCode, CheckPoint, WaitHint;
    }

    [DllImport("advapi32.dll", EntryPoint = "StartServiceCtrlDispatcherW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartServiceCtrlDispatcher([In] ServiceTableEntry[] table);

    [DllImport("advapi32.dll", EntryPoint = "RegisterServiceCtrlHandlerExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint RegisterServiceCtrlHandlerEx(string name, HandlerCallback callback, nint context);

    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetServiceStatus(nint statusHandle, in ServiceStatus status);
}
