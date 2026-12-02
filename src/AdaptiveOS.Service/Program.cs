// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;

namespace AdaptiveOS.Service;

internal static class Program
{
    private const string Usage = """
        AdaptiveOS.Service --console
        Runs the sensor loop in the foreground until Ctrl+C. Service control manager hosting is not
        implemented yet (CORE-03); the process refuses to start without --console.
        """;

    private static int Main(string[] args)
    {
        if (args is not ["--console"])
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        int code = TelemetryMonitor.Run(null, true, stop.Token,
            sample => Console.WriteLine(JsonSerializer.Serialize(sample, CoreJson.Options)));
        return code == TelemetryMonitor.Cancelled ? 0 : code;
    }
}
