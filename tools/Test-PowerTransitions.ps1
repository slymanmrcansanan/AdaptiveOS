# SPDX-License-Identifier: GPL-3.0-or-later
# Run after a Release build in a Windows PowerShell console with AC connected.
[CmdletBinding()]
param([string]$EvidencePath, [switch]$UseCurrentTranscript)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
$start = New-Object System.Diagnostics.ProcessStartInfo
$start.FileName = (Resolve-Path -LiteralPath $exe).Path
$start.Arguments = 'watch'
$start.UseShellExecute = $false
$start.RedirectStandardOutput = $true

function Wait-PowerSample([string]$Source, [string]$Wake, [int]$TimeoutSeconds) {
    $sourceLabel = if ($Source -eq 'online') { 'priz' } else { 'pil' }
    $wakeLabel = if ($Wake -eq 'timer') { 'zamanlayıcı' } else { 'güç bildirimi' }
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
            throw "CLI beklenen örnekten önce kapandı. Çıkış kodu $($proc.ExitCode)."
        }
        $samples.Add($line)
        $last = $line | ConvertFrom-Json
        if ($last.notificationError -ne 0) {
            throw "Güç bildirimi kaydedilemedi. Hata kodu $($last.notificationError)."
        }
        if ($last.acLine -eq $Source -and $last.wake -eq $Wake) {
            Write-Host "Doğrulandı: $sourceLabel / $wakeLabel ($($last.utc))"
            return
        }
    }
    throw "$TimeoutSeconds saniyede $sourceLabel / $wakeLabel görülmedi. Günlükteki son değer: $($last.acLine) / $($last.wake)."
}

if (-not $UseCurrentTranscript) {
    if (-not $EvidencePath) {
        $artifacts = Join-Path $root 'artifacts'
        $null = New-Item -ItemType Directory -Path $artifacts -Force
        $stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
        $EvidencePath = Join-Path $artifacts "acer-power-transitions-$stamp.txt"
    }
    Start-Transcript -Path $EvidencePath -Append | Out-Null
}
$proc = $null
$samples = New-Object 'System.Collections.Generic.List[string]'
try {
    if (-not $UseCurrentTranscript) {
        $revision = git -C $root rev-parse HEAD
        if ($LASTEXITCODE -ne 0) { throw 'Git revizyonu okunamadı.' }
        Write-Host "Revizyon $revision"
        Write-Host 'Çalışma ağacı durumu'
        git -C $root status --short | ForEach-Object { Write-Host $_ }
        if ($LASTEXITCODE -ne 0) { throw 'Git çalışma ağacı durumu okunamadı.' }
    }

    $null = Read-Host 'Adaptör takılıyken ve çıkarmaya hazır olduğunuzda Enter tuşuna basın'
    Write-Host 'Prizden çalıştığı doğrulanıyor. Sarı mesajı bekleyin.'
    $proc = [Diagnostics.Process]::Start($start)
    Wait-PowerSample 'online' 'timer' 15
    Write-Host "$([DateTimeOffset]::UtcNow.ToString('o')) ŞİMDİ adaptörün ucunu Acer’dan çıkarın. Pil simgesine bakın ve sonraki sarı mesajı bekleyin." -ForegroundColor Yellow
    Wait-PowerSample 'offline' 'power-notification' 45
    Write-Host "$([DateTimeOffset]::UtcNow.ToString('o')) Pil algılandı. ŞİMDİ adaptörü tekrar takın ve bekleyin." -ForegroundColor Yellow
    Wait-PowerSample 'online' 'power-notification' 45
    Write-Host 'F2-01 geçti. Acer prizden pile ve tekrar prize geçti.' -ForegroundColor Green
}
catch {
    if (-not $UseCurrentTranscript) {
        Write-Host "F2-01 tekrar gerekli. $($_.Exception.Message)"
    }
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
        if ($samples.Count) {
            Write-Host 'F2-01 ham örnekleri'
            Write-Host ($samples -join [Environment]::NewLine)
        }
        if (-not $UseCurrentTranscript) {
            Stop-Transcript | Out-Null
            Write-Host "Günlük dosyası: $EvidencePath"
        }
    }
}
