// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Text.Json;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;

namespace AdaptiveOS.Service;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            switch (args)
            {
                case ["--service"] or ["--validation-service"]:
                    var runtime = new ServiceRuntime(args[0] == "--validation-service");
                    return new WindowsServiceHost("AdaptiveOS", runtime.Run).Run();
                case ["--restore-offline"]:
                    ServiceRuntime.RestoreOffline();
                    return 0;
                case ["--console"]:
                    return RunConsole();
                default:
                    Console.Error.WriteLine("Use the AdaptiveOS SCM registration or run --console for foreground telemetry.");
                    return 2;
            }
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException or
            InvalidDataException or JsonException or InvalidOperationException or AggregateException)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static int RunConsole()
    {
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        try
        {
            int code = TelemetryMonitor.Run(null, true, stop.Token,
                sample => Console.WriteLine(JsonSerializer.Serialize(sample, CoreJson.Options)));
            return code == TelemetryMonitor.Cancelled ? 0 : code;
        }
        finally { Console.CancelKeyPress -= cancel; }
    }
}
