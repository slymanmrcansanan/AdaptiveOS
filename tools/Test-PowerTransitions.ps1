# SPDX-License-Identifier: GPL-3.0-or-later
# Run after a Release build in a Windows PowerShell console with AC connected.
[CmdletBinding()]
param([string]$EvidencePath)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
$start = New-Object System.Diagnostics.ProcessStartInfo
$start.FileName = (Resolve-Path -LiteralPath $exe).Path
$start.Arguments = 'watch'
$start.UseShellExecute = $false
$start.RedirectStandardOutput = $true

function Wait-PowerSample([string]$Source, [string]$Wake, [int]$TimeoutSeconds) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $last = $null
    while ($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $remainingMs = [int][Math]::Ceiling(1000 * ($TimeoutSeconds - $timer.Elapsed.TotalSeconds))
        if ($remainingMs -le 0) { break }
        $read = $proc.StandardOutput.ReadLineAsync()
        if (-not $read.Wait($remainingMs)) { break }
        $line = $read.GetAwaiter().GetResult()
        if ($null -eq $line) {
            $proc.WaitForExit()
            throw "CLI exited before the expected sample. Exit code $($proc.ExitCode)."
        }
        Write-Host $line
        $last = $line | ConvertFrom-Json
        if ($last.notificationError -ne 0) {
            throw "Power notification registration failed. Error $($last.notificationError)."
        }
        if ($last.acLine -eq $Source -and $last.wake -eq $Wake) {
            Write-Host "Observed $Source / $Wake at $($last.utc)"
            return
        }
    }
    throw "No $Source / $Wake sample within $TimeoutSeconds seconds. Last source/wake: $($last.acLine) / $($last.wake)."
}

if (-not $EvidencePath) {
    $artifacts = Join-Path $root 'artifacts'
    $null = New-Item -ItemType Directory -Path $artifacts -Force
    $stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
    $EvidencePath = Join-Path $artifacts "acer-power-transitions-$stamp.txt"
}
Start-Transcript -Path $EvidencePath -Append | Out-Null
$proc = $null
try {
    $revision = git -C $root rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Git revision unavailable.' }
    Write-Host "Revision $revision"
    Write-Host 'Working tree status'
    git -C $root status --short | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw 'Git working-tree status unavailable.' }

    $null = Read-Host 'Keep AC connected. Press Enter when ready to unplug at the next prompt'
    Write-Host 'Startup and AC baseline. Keep AC connected.'
    $proc = [Diagnostics.Process]::Start($start)
    Wait-PowerSample 'online' 'timer' 15
    Write-Host "$([DateTimeOffset]::UtcNow.ToString('o')) Unplug the AC adapter from the laptop now." -ForegroundColor Yellow
    Wait-PowerSample 'offline' 'power-notification' 45
    Write-Host "$([DateTimeOffset]::UtcNow.ToString('o')) Reconnect the AC adapter now." -ForegroundColor Yellow
    Wait-PowerSample 'online' 'power-notification' 45
    Write-Host 'F2-01 power transitions passed.'
}
catch {
    Write-Host "F2-01 failed. $($_.Exception.Message)"
    throw
}
finally {
    try {
        if ($null -ne $proc) {
            if (-not $proc.HasExited) {
                $proc.Kill()
                $proc.WaitForExit()
            }
            $proc.Dispose()
        }
    }
    finally {
        Stop-Transcript | Out-Null
        Write-Host "Evidence $EvidencePath"
    }
}
