# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param([ValidateRange(1024,131072)][int]$AssetCount = 49152, [ValidateRange(1,256)][int]$ChunkCount = 24,
    [switch]$ObserveOnly)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Service-Setup.ps1"
if (-not $ObserveOnly) { Assert-AdaptiveOSAdministrator }
$repo = Split-Path $PSScriptRoot
$cli = Join-Path $repo 'src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.dll'
$build = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
$fixture = Join-Path $repo 'tests\fixtures\BuildPressure.proj'
$outputDir = New-Item -ItemType Directory -Path (Join-Path $repo ('artifacts\proc-03-' + [Guid]::NewGuid().ToString('N')))
Add-Type -Path "$PSScriptRoot\BuildResponseProbe.cs" -ReferencedAssemblies System.Windows.Forms,System.Drawing

function Get-Mode([string[]]$ModeArgs) {
    $json = & $machineDotnet $cli build-throttle @ModeArgs
    if ($LASTEXITCODE -ne 0) { throw "Build throttle request failed: $json" }
    ($json | ConvertFrom-Json).buildThrottle
}

function Get-Percentile([double[]]$Values, [double]$Fraction) {
    $sorted = @($Values | Sort-Object)
    [math]::Round($sorted[[int][math]::Ceiling($sorted.Count * $Fraction) - 1], 3)
}

function Measure-Trial([string]$Id, [string]$Mode, [int]$Count, [int]$Chunks, [int]$HoldSeconds) {
    if (-not $ObserveOnly) { $null = Get-Mode $Mode }
    $power = & $machineDotnet $cli sample | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the power source and active plan.' }
    $dir = New-Item -ItemType Directory -Path (Join-Path $outputDir $Id)
    $done = Join-Path $dir 'compiled'
    $start = [Diagnostics.ProcessStartInfo]::new($build,
        ('-nologo -nr:false -v:minimal "{0}" -p:AssetCount={1} "-p:TrialDir={2}" -p:HoldSeconds={3} -p:ChunkCount={4}' -f $fixture,$Count,$dir.FullName,$HoldSeconds,$Chunks))
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $samples = [Collections.Generic.List[double]]::new()
    $foreground = [Collections.Generic.List[double]]::new()
    $timeouts = 0
    $observations = [Collections.Generic.List[object]]::new()
    $serviceSamples = [Collections.Generic.List[object]]::new()
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $worker = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $worker.StandardOutput.ReadToEndAsync()
        $stderr = $worker.StandardError.ReadToEndAsync()
        $baselineEco = [BuildResponseProbe]::EcoPolicy($worker)
        $baselinePriority = $worker.PriorityClass.ToString()
        if ($baselinePriority -ne 'Normal' -or $baselineEco -ne 'automatic') { throw "Unexpected worker baseline: $baselinePriority/$baselineEco" }
        $buildMs = $null
        $firstApplied = $null
        $restored = $false
        $nextRead = 0
        $nextServiceRead = 7500
        $foregroundReads = 0
        $buildReads = 0
        while (-not $worker.HasExited) {
            if ($clock.Elapsed.TotalMinutes -gt 4) { throw 'Build benchmark trial timed out.' }
            if ($null -eq $buildMs -and [IO.File]::Exists($done)) { $buildMs = $clock.Elapsed.TotalMilliseconds }
            if (-not $ObserveOnly -and $clock.ElapsedMilliseconds -ge $nextServiceRead) {
                $serviceSamples.Add([ordered]@{ms=$clock.ElapsedMilliseconds; state=(Get-Mode)})
                $nextServiceRead = $clock.ElapsedMilliseconds + 7500
            }
            if ($null -eq $buildMs) {
                $samples.Add($probe.Ping("$Id - $Mode"))
                $ping = $probe.PingForeground()
                if ($ping -ge 0) { $foreground.Add($ping) }
                elseif ($ping -eq -2) { $timeouts++ }
            }
            if ($clock.ElapsedMilliseconds -ge $nextRead) {
                $nextRead = $clock.ElapsedMilliseconds + 250
                $worker.Refresh()
                if ($worker.HasExited) { break }
                $priority = $worker.PriorityClass.ToString()
                $eco = [BuildResponseProbe]::EcoPolicy($worker)
                $observations.Add([ordered]@{ms=$clock.ElapsedMilliseconds; priority=$priority; eco=$eco})
                if ($null -eq $buildMs) {
                    $buildReads++
                    if ($probe.IsForeground()) { $foregroundReads++ }
                    if ($priority -eq 'BelowNormal' -and $null -eq $firstApplied) {
                        $firstApplied = $clock.ElapsedMilliseconds
                    }
                } elseif ($null -ne $firstApplied -and $priority -eq $baselinePriority -and $eco -eq $baselineEco) {
                    $restored = $true
                }
            }
            Start-Sleep -Milliseconds 40
        }
        $worker.WaitForExit()
        if ($worker.ExitCode -ne 0 -or -not [IO.File]::Exists($done)) { throw ("Build failed: " + $stdout.Result + $stderr.Result) }
        if ($null -eq $buildMs) { $buildMs = $clock.Elapsed.TotalMilliseconds }
        $digest = (Get-FileHash -LiteralPath (Join-Path $dir 'Assets.g.cs')).Hash
        $foregroundP95 = $null
        if ($foreground.Count) { $foregroundP95 = Get-Percentile $foreground.ToArray() 0.95 }
        $ecoUnchanged = @($observations | Where-Object { $_.eco -ne $baselineEco }).Count -eq 0
        $row = [pscustomobject][ordered]@{
            id=$Id; mode=$Mode; pid=$worker.Id; assets=$Count; chunks=$Chunks; manifestHash=$digest; buildSeconds=[math]::Round($buildMs / 1000, 3)
            samples=$samples.Count; p50ms=(Get-Percentile $samples.ToArray() 0.50); p95ms=(Get-Percentile $samples.ToArray() 0.95)
            p99ms=(Get-Percentile $samples.ToArray() 0.99); foregroundChecks=$foregroundReads; checks=$buildReads
            firstAppliedMs=$firstApplied; restoredWhileAlive=$restored; baselineEco=$baselineEco; ecoUnchanged=$ecoUnchanged
            foregroundSamples=$foreground.Count; foregroundTimeouts=$timeouts; workerCpuSeconds=$worker.TotalProcessorTime.TotalSeconds
            foregroundP95ms=$foregroundP95
            acLine=$power.acLine; activeScheme=$power.activeScheme
        }
        [pscustomobject]@{result=$row; latencyMs=$samples; foregroundMs=$foreground; osObservations=$observations; serviceSamples=$serviceSamples} | ConvertTo-Json -Depth 5 -Compress |
            Set-Content -LiteralPath (Join-Path $dir 'trial.json') -Encoding UTF8
        Write-Host ($row | ConvertTo-Json -Compress)
        if (-not $ObserveOnly -and -not $ecoUnchanged) { throw "Worker EcoQoS changed during $Id. Raw observations: $dir" }
        if ($Id -ne 'warmup' -and $Mode -eq 'on' -and ($null -eq $firstApplied -or -not $restored)) {
            throw "No verified automatic apply/release during $Id. Raw observations: $dir"
        }
        if ($Mode -eq 'off' -and ($observations | Where-Object { $_.priority -ne $baselinePriority -or $_.eco -ne $baselineEco })) {
            throw "Control worker changed during $Id."
        }
        $row
    }
    finally {
        if (-not $worker.HasExited) { $worker.Kill(); $worker.WaitForExit() }
        $worker.Dispose()
    }
}

$initial = if (-not $ObserveOnly) { Get-Mode }
$probe = [BuildResponseProbe]::new()
try {
    Write-Output "Benchmark directory $outputDir"
    if ($ObserveOnly) {
        $probe.PinForeground()
        $single = Measure-Trial 'observe' 'unchanged' $AssetCount $ChunkCount 35
        $single | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $outputDir 'results.json') -Encoding UTF8
        return
    }
    $null = Measure-Trial 'warmup' 'off' 1024 1 1
    $probe.PinForeground()
    $rows = @(Measure-Trial 'A1' 'off' $AssetCount $ChunkCount 35
              Measure-Trial 'B1' 'on'  $AssetCount $ChunkCount 35
              Measure-Trial 'B2' 'on'  $AssetCount $ChunkCount 35
              Measure-Trial 'A2' 'off' $AssetCount $ChunkCount 35)
    if (@($rows.manifestHash | Select-Object -Unique).Count -ne 1) { throw 'Build inputs or generated source differed.' }
    if (@($rows.acLine | Select-Object -Unique).Count -ne 1 -or @($rows.activeScheme | Select-Object -Unique).Count -ne 1) {
        throw 'Power source or plan differed between trials. See the individual trial records.'
    }
    $rows | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $outputDir 'results.json') -Encoding UTF8
}
finally {
    try { if (-not $ObserveOnly) { if ($initial.enabled) { $null = Get-Mode 'on' } else { $null = Get-Mode 'off' } } }
    finally { $probe.Dispose() }
}
