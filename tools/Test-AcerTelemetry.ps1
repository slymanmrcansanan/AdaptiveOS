# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param([ValidateRange(2, 120)][int]$Intervals = 36)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$null = New-Item -ItemType Directory -Path $artifacts -Force
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
$log = Join-Path $artifacts "acer-telemetry-$stamp.txt"
$cli = Join-Path $root 'src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'

function Save-SleepObservation {
    $start = New-Object Diagnostics.ProcessStartInfo
    $start.FileName = $cli
    $start.Arguments = 'watch'
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $monitor = [Diagnostics.Process]::Start($start)
    try {
        $samples = $monitor.StandardOutput.ReadToEndAsync()
        Start-Sleep -Seconds 6
        Write-Host "$([DateTimeOffset]::UtcNow.ToString('o')) F2-02 sleep requested."
        $null = Read-Host 'Use Start > Power > Sleep. Wait about 15 seconds before waking the laptop. Press Enter after waking'
        Write-Host "$([DateTimeOffset]::UtcNow.ToString('o')) F2-02 wake acknowledged."
        Start-Sleep -Seconds 12
        if ($monitor.HasExited) { throw "Sleep monitor exited with code $($monitor.ExitCode)." }
        powercfg /lastwake | Out-Host
    }
    finally {
        if (-not $monitor.HasExited) {
            $monitor.Kill()
        }
        $monitor.WaitForExit()
        Write-Host ($samples.GetAwaiter().GetResult())
        $monitor.Dispose()
    }
    Write-Host 'F2-02 sleep capture collected.'
}

function Read-CpuCounter {
    Get-CimInstance -ClassName Win32_PerfRawData_PerfOS_Processor -Filter "Name='_Total'" -Property PercentProcessorTime,Timestamp_Sys100NS -OperationTimeoutSec 10
}

function Read-State {
    $line = & $cli sample
    if ($LASTEXITCODE -ne 0) { throw "CLI sample failed with code $LASTEXITCODE." }
    $line | ConvertFrom-Json
}

function Save-IdleComparison([string]$Source) {
    $start = Read-State
    if ($start.acLine -ne $Source) { throw "Expected $Source, observed $($start.acLine)." }
    Write-Host "F2-03 $Source with CLI watch ($Intervals intervals). Keep the workload idle."
    $withBefore = Read-CpuCounter
    $monitor = & "$PSScriptRoot\Measure-Monitor.ps1" -Intervals $Intervals | ConvertFrom-Json
    $withAfter = Read-CpuCounter
    $between = Read-State
    if ($monitor.notificationError -ne 0) { throw "Power notification registration failed. Error $($monitor.notificationError)." }

    Write-Host "F2-03 $Source without CLI watch ($($monitor.elapsedSeconds) seconds). Keep the same workload."
    $withoutBefore = Read-CpuCounter
    Start-Sleep -Milliseconds ([int][Math]::Ceiling(1000 * $monitor.elapsedSeconds))
    $withoutAfter = Read-CpuCounter
    $end = Read-State

    foreach ($state in @($start, $between, $end)) {
        if ($state.acLine -ne $Source -or $state.activeScheme -ne $start.activeScheme) {
            throw "Power source or plan changed. Observed $($state.acLine) / $($state.activeScheme) at $($state.utc)."
        }
    }

    $readings = [ordered]@{}
    foreach ($run in @(@{ Key = 'withWatch'; Before = $withBefore; After = $withAfter },
                         @{ Key = 'withoutWatch'; Before = $withoutBefore; After = $withoutAfter })) {
        $period = [decimal]$run.After.Timestamp_Sys100NS - [decimal]$run.Before.Timestamp_Sys100NS
        $idle = [decimal]$run.After.PercentProcessorTime - [decimal]$run.Before.PercentProcessorTime
        if ($period -le 0 -or $idle -lt 0 -or $idle -gt $period) { throw 'Invalid PerfOS CPU counter interval.' }
        $readings[$run.Key] = [ordered]@{
            elapsedSeconds = [Math]::Round($period / 10000000, 3)
            systemCpuPercent = [Math]::Round(100 * (1 - $idle / $period), 2)
        }
    }
    Write-Host ([ordered]@{
        acLine = $Source
        activeScheme = $start.activeScheme
        workload = 'idle desktop'
        startUtc = $start.utc
        endUtc = $end.utc
        batteryPercentStart = $start.batteryPercent
        batteryPercentEnd = $end.batteryPercent
        system = $readings
        cliWatch = $monitor
    } | ConvertTo-Json -Depth 5)
}

Write-Host "Evidence $log"
Start-Transcript -Path $log | Out-Null
try { & "$PSScriptRoot\Test-Project.ps1" | Out-Host }
finally { Stop-Transcript | Out-Null }

$failed = @()
try { & "$PSScriptRoot\Test-PowerTransitions.ps1" -EvidencePath $log }
catch {
    $failed += 'F2-01'
    Write-Warning $_.Exception.Message
}

Start-Transcript -Path $log -Append | Out-Null
try {
    $null = Read-Host 'Connect AC and keep it connected for the sleep test. Press Enter when ready'
    try { Save-SleepObservation }
    catch {
        $failed += 'F2-02'
        Write-Warning $_.Exception.Message
    }

    $null = Read-Host 'Keep AC connected. Leave the desktop idle and press Enter to start the comparison'
    try { Save-IdleComparison 'online' }
    catch {
        $failed += 'F2-03 AC'
        Write-Warning $_.Exception.Message
    }

    $null = Read-Host 'Unplug the AC adapter, confirm Windows is on battery, and press Enter for the second comparison'
    try { Save-IdleComparison 'offline' }
    catch {
        $failed += 'F2-03 battery'
        Write-Warning $_.Exception.Message
    }
    if ($failed.Count) { throw "Incomplete stages: $($failed -join ', ')." }
    Write-Host 'F2 telemetry captures collected.'
}
finally {
    Stop-Transcript | Out-Null
    Write-Host "Evidence $log"
}
