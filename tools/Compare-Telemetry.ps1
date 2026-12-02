# SPDX-License-Identifier: GPL-3.0-or-later
# Compare overlapping windows from the CLI and Windows PerfOS on the same host.
[CmdletBinding()]
param([ValidateRange(2, 120)][int]$Intervals = 7)

$ErrorActionPreference = 'Stop'
function Read-PerfCpu {
    Get-CimInstance -ClassName Win32_PerfRawData_PerfOS_Processor -Filter "Name='_Total'" -Property PercentProcessorTime,Timestamp_Sys100NS -OperationTimeoutSec 10
}
$null = Read-PerfCpu
$exe = Join-Path $PSScriptRoot '..\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
$start = New-Object Diagnostics.ProcessStartInfo
$start.FileName = (Resolve-Path -LiteralPath $exe).Path
$start.Arguments = 'watch ' + ($Intervals + 1)
$start.UseShellExecute = $false
$start.RedirectStandardOutput = $true
$proc = [Diagnostics.Process]::Start($start)
try {
    $null = $proc.StandardOutput.ReadLine()
    $before = Read-PerfCpu
    $elapsed = 0.0
    $weighted = 0.0
    for ($i = 0; $i -lt $Intervals; $i++) {
        $last = $proc.StandardOutput.ReadLine() | ConvertFrom-Json
        if ($last.cpuStatus -ne 'ok') { throw 'Missing valid CLI CPU sample.' }
        $elapsed += $last.windowMs
        $weighted += $last.windowMs * $last.cpuBusyPercent
    }
    $after = Read-PerfCpu
    $proc.WaitForExit()
    if ($proc.ExitCode -ne 0) { throw ('Monitor exit code ' + $proc.ExitCode) }
    $period = [decimal]$after.Timestamp_Sys100NS - [decimal]$before.Timestamp_Sys100NS
    $idle = [decimal]$after.PercentProcessorTime - [decimal]$before.PercentProcessorTime
    if ($period -le 0 -or $idle -lt 0 -or $idle -gt $period) { throw 'Invalid PerfOS counter interval.' }
    $os = Get-CimInstance Win32_OperatingSystem -Property TotalVisibleMemorySize,FreePhysicalMemory
    [pscustomobject]@{
        intervals = $Intervals
        cliPercent = [Math]::Round($weighted / $elapsed, 2)
        perfOsPercent = [Math]::Round(100 * (1 - $idle / $period), 2)
        cliWindowMs = [Math]::Round($elapsed, 1)
        perfWindowMs = [Math]::Round($period / 10000, 1)
        cliTotalBytes = $last.totalPhysicalBytes
        osTotalBytes = [uint64]$os.TotalVisibleMemorySize * 1024
        cliAvailableBytes = $last.availablePhysicalBytes
        osFreeBytes = [uint64]$os.FreePhysicalMemory * 1024
    } | ConvertTo-Json
}
finally {
    if (-not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    $proc.Dispose()
}
