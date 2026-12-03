# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param([ValidateRange(2, 120)][int]$Intervals = 36, [switch]$Menu)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$null = New-Item -ItemType Directory -Path $artifacts -Force
$log = if ($Menu) {
    Join-Path $artifacts 'acer-test.txt'
} else {
    $stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
    Join-Path $artifacts "acer-telemetry-$stamp.txt"
}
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
        $requested = [DateTimeOffset]::UtcNow
        Write-Host "$($requested.ToString('o')) F2-02 uyku istemi."
        Write-Host 'ŞİMDİ Başlat → Güç → Uyku seçin. Yaklaşık 15 saniye sonra bilgisayarı uyandırın.' -ForegroundColor Yellow
        $null = Read-Host 'Masaüstüne döndükten sonra burada Enter tuşuna basın'
        $acknowledged = [DateTimeOffset]::UtcNow
        Write-Host "$($acknowledged.ToString('o')) Uyanış sonrası Enter alındı. Son örnekler için 12 saniye bekleyin."
        Start-Sleep -Seconds 12
        if ($monitor.HasExited) { throw "Uyku izleyicisi kapandı. Çıkış kodu $($monitor.ExitCode)." }
        powercfg /lastwake | Out-Host
    }
    finally {
        if (-not $monitor.HasExited) {
            $monitor.Kill()
        }
        $monitor.WaitForExit()
        $raw = $samples.GetAwaiter().GetResult()
        Write-Host $raw
        $monitor.Dispose()
    }
    $rows = $raw -split '\r?\n' | Where-Object { $_ } | ForEach-Object { $_ | ConvertFrom-Json }
    $before = $rows | Where-Object { [DateTimeOffset]$_.utc -lt $requested } | Select-Object -Last 1
    $after = $rows | Where-Object { [DateTimeOffset]$_.utc -ge $acknowledged } | Select-Object -First 1
    if (-not $before -or -not $after) { throw 'Uyku isteminden önce ve Enter sonrasında örnek alınamadı.' }
    Write-Host "Uyku isteminden önceki son örnek $($before.utc). Enter sonrası ilk örnek $($after.utc), CPU durumu $($after.cpuStatus)."
}

function Read-CpuCounter {
    Get-CimInstance -ClassName Win32_PerfRawData_PerfOS_Processor -Filter "Name='_Total'" -Property PercentProcessorTime,Timestamp_Sys100NS -OperationTimeoutSec 10
}

function Read-State {
    $line = & $cli sample
    if ($LASTEXITCODE -ne 0) { throw "CLI örnek veremedi. Çıkış kodu $LASTEXITCODE." }
    $line | ConvertFrom-Json
}

function Save-IdleComparison([string]$Source, [string]$Label) {
    $start = Read-State
    if ($start.acLine -ne $Source) { throw "$Label koşulu başlamadı. Beklenen kaynak $Source, görülen $($start.acLine)." }
    $estimatedSeconds = $Intervals * 5
    Write-Host "$Label · 1/2 · İzleyici açık. Bilgisayarı boşta bırakın. Yaklaşık $estimatedSeconds saniye."
    $withBefore = Read-CpuCounter
    $monitor = & "$PSScriptRoot\Measure-Monitor.ps1" -Intervals $Intervals | ConvertFrom-Json
    $withAfter = Read-CpuCounter
    $between = Read-State
    if ($monitor.notificationError -ne 0) { throw "Güç bildirimi kaydedilemedi. Hata kodu $($monitor.notificationError)." }
    if ($between.acLine -ne $Source -or $between.activeScheme -ne $start.activeScheme) {
        throw "Güç kaynağı veya plan değişti. $($between.acLine) / $($between.activeScheme)."
    }

    Write-Host "$Label · 2/2 · İzleyici kapalı. Yaklaşık $([Math]::Ceiling($monitor.elapsedSeconds)) saniye bekleyin."
    $withoutBefore = Read-CpuCounter
    Start-Sleep -Milliseconds ([int][Math]::Ceiling(1000 * $monitor.elapsedSeconds))
    $withoutAfter = Read-CpuCounter
    $end = Read-State

    if ($end.acLine -ne $Source -or $end.activeScheme -ne $start.activeScheme) {
        throw "Güç kaynağı veya plan değişti. $($end.acLine) / $($end.activeScheme)."
    }

    $readings = [ordered]@{}
    foreach ($run in @(@{ Key = 'withWatch'; Before = $withBefore; After = $withAfter },
                         @{ Key = 'withoutWatch'; Before = $withoutBefore; After = $withoutAfter })) {
        $period = [decimal]$run.After.Timestamp_Sys100NS - [decimal]$run.Before.Timestamp_Sys100NS
        $idle = [decimal]$run.After.PercentProcessorTime - [decimal]$run.Before.PercentProcessorTime
        if ($period -le 0 -or $idle -lt 0 -or $idle -gt $period) { throw 'Windows CPU sayacı geçerli bir aralık vermedi.' }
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

$runTelemetry = $true
$powerOnly = $false
if ($Menu) {
    if ([Console]::IsInputRedirected -or [Console]::IsOutputRedirected) {
        $runTelemetry = $false
    } else {
        Write-Host 'AdaptiveOS · Acer testleri'
        Write-Host 'Enter   Cihaz testi (priz, uyku ve boşta ölçüm)'
        Write-Host '1       Yalnız otomatik kontroller'
        Write-Host '2       Priz geçişi ve pilde boşta ölçüm'
        do {
            $choice = ([string](Read-Host 'Enter, 1 veya 2')).Trim()
        } until ($choice -in @('', '1', '2'))
        $runTelemetry = $choice -ne '1'
        $powerOnly = $choice -eq '2'
    }
}

Write-Host "Günlük dosyası: $log"
Start-Transcript -Path $log | Out-Null
try {
    Write-Host 'Release derlemesi ve otomatik testler çalışıyor. Bu sırada işlem gerekmiyor.'
    & "$PSScriptRoot\Test-Project.ps1" -WithMeasurements:(-not $runTelemetry) -RecordRevision | Out-Host
    Write-Host 'Otomatik testler geçti.' -ForegroundColor Green
    if (-not $runTelemetry) { return }

    $results = [ordered]@{}
    $stepCount = if ($powerOnly) { 2 } else { 4 }
    Write-Host "[1/$stepCount] F2-01 · Priz → pil → priz" -ForegroundColor Cyan
    try {
        & "$PSScriptRoot\Test-PowerTransitions.ps1" -UseCurrentTranscript
        $results['F2-01 Priz geçişi'] = 'Geçti'
    }
    catch {
        $results['F2-01 Priz geçişi'] = 'Tekrar gerekli'
        Write-Warning $_.Exception.Message
    }

    if (-not $powerOnly) {
        Write-Host '[2/4] F2-02 · Uyku ve uyanış' -ForegroundColor Cyan
        try {
            if ((Read-State).acLine -ne 'online') {
                $null = Read-Host 'Uyku testi için adaptörü takın, sonra Enter tuşuna basın'
            }
            Save-SleepObservation
            $results['F2-02 Uyku'] = 'Kayıt alındı, incelenecek'
        }
        catch {
            $results['F2-02 Uyku'] = 'Tekrar gerekli'
            Write-Warning $_.Exception.Message
        }

        Write-Host '[3/4] F2-03 · Prizde boşta ölçüm' -ForegroundColor Cyan
        try {
            Save-IdleComparison 'online' 'Prizde'
            $results['F2-03 Prizde'] = 'Ölçüm alındı'
        }
        catch {
            $results['F2-03 Prizde'] = 'Tekrar gerekli'
            Write-Warning $_.Exception.Message
        }
    }

    Write-Host "[$stepCount/$stepCount] F2-03 · Pilde boşta ölçüm" -ForegroundColor Cyan
    $null = Read-Host 'Adaptörü çıkarın. Windows pil simgesi değişince Enter tuşuna basın'
    try {
        Save-IdleComparison 'offline' 'Pilde'
        $results['F2-03 Pilde'] = 'Ölçüm alındı'
    }
    catch {
        $results['F2-03 Pilde'] = 'Tekrar gerekli'
        Write-Warning $_.Exception.Message
    }
    Write-Host 'Sonuç özeti'
    foreach ($result in $results.GetEnumerator()) {
        Write-Host "$($result.Key) · $($result.Value)"
    }
    Write-Host 'Adaptörü yeniden takabilirsiniz.'
    if ($results.Values -contains 'Tekrar gerekli') { throw 'Bazı cihaz adımlarının tekrarlanması gerekiyor. Özete bakın.' }
}
finally {
    Stop-Transcript | Out-Null
    Write-Host "Paylaşılacak günlük: $log"
}
