# SPDX-License-Identifier: GPL-3.0-or-later
# Run after a Release build. Reports only the CLI process; first sample warms the runtime.
[CmdletBinding()]
param([ValidateRange(2, 120)][int]$Intervals = 8)

$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot '..\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
$start = New-Object System.Diagnostics.ProcessStartInfo
$start.FileName = (Resolve-Path -LiteralPath $exe).Path
$start.Arguments = 'watch ' + ($Intervals + 2)
$start.UseShellExecute = $false
$start.RedirectStandardOutput = $true
$proc = [Diagnostics.Process]::Start($start)
try {
    function Read-Sample {
        $line = $proc.StandardOutput.ReadLine()
        if ($null -eq $line) { throw 'Monitor exited before the expected sample.' }
        return ($line | ConvertFrom-Json)
    }
    $first = Read-Sample
    $proc.Refresh()
    $initialCpu = $proc.TotalProcessorTime
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $working = @()
    $private = @()
    $windows = @()
    for ($i = 0; $i -lt $Intervals; $i++) {
        $sample = Read-Sample
        $proc.Refresh()
        $working += $proc.WorkingSet64
        $private += $proc.PrivateMemorySize64
        $windows += $sample.windowMs
    }
    $timer.Stop()
    $cpuMs = ($proc.TotalProcessorTime - $initialCpu).TotalMilliseconds
    $null = Read-Sample
    $proc.WaitForExit()
    if ($proc.ExitCode -ne 0) { throw ('Monitor exit code ' + $proc.ExitCode) }
    [pscustomobject]@{
        utc = [DateTimeOffset]::UtcNow.ToString('o')
        intervals = $Intervals
        elapsedSeconds = [Math]::Round($timer.Elapsed.TotalSeconds, 3)
        processCpuMs = $cpuMs
        percentOfOneLogicalCpu = [Math]::Round(100 * $cpuMs / $timer.Elapsed.TotalMilliseconds, 3)
        workingSetMinMiB = [Math]::Round(($working | Measure-Object -Minimum).Minimum / 1MB, 2)
        workingSetMaxMiB = [Math]::Round(($working | Measure-Object -Maximum).Maximum / 1MB, 2)
        privateMaxMiB = [Math]::Round(($private | Measure-Object -Maximum).Maximum / 1MB, 2)
        sampleWindowMs = $windows
        firstWake = $first.wake
        notificationError = $first.notificationError
    } | ConvertTo-Json -Depth 3
}
finally {
    if (-not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    $proc.Dispose()
}
