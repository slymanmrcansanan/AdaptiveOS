# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param([switch]$MeasureIdle)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Service-Setup.ps1"
Assert-AdaptiveOSAdministrator
$cli = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.dll'))
$data = Join-Path $installPath 'data'
$marker = Join-Path $data 'validation-marker'

function Invoke-ServiceCli {
    param([string[]]$Command, [string]$ExpectedError)
    $json = & $machineDotnet $cli @Command
    $code = $LASTEXITCODE
    $response = $json | ConvertFrom-Json
    if ($ExpectedError) {
        if ($code -ne 1 -or $response.error -ne $ExpectedError) {
            throw "Expected $ExpectedError for $Command, got exit $code and $json"
        }
        Write-Output "$Command => $ExpectedError"
    } else {
        if ($code -ne 0 -or $response.error -or -not $response.state) {
            throw "Service command $Command failed (exit $code): $json"
        }
        $response.state
    }
}

function Wait-ServiceSample([int]$PreviousPid) {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        $registered = Get-AdaptiveOSService
        if ($registered.State -eq 'Running' -and $registered.ProcessId -ne $PreviousPid) {
            $state = Invoke-ServiceCli -Command 'service-status'
            if ($state.processId -eq $registered.ProcessId -and $state.sample) { return $state }
        }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "No service sample from a new process after PID $PreviousPid."
}

function Assert-ServiceState($State, [int]$Crashes, [bool]$SafeMode, [bool]$Applied, [string]$Label) {
    $active = [int]$Applied
    if ($State.consecutiveCrashes -ne $Crashes -or $State.safeMode -ne $SafeMode -or
        $State.validationApplied -ne $Applied -or $State.activeEntries -ne $active -or $State.conflicts -ne 0 -or
        (Test-Path -LiteralPath $marker) -ne $Applied) {
        throw "$Label failed. Status: $($State | ConvertTo-Json -Compress -Depth 4)"
    }
    if (Test-Path -LiteralPath (Join-Path $data 'journal.json')) {
        $journal = Get-Content -LiteralPath (Join-Path $data 'journal.json') -Raw | ConvertFrom-Json
        $expected = if ($Applied) { 'applied' } else { 'reverted' }
        if ($journal.entries[-1].state -ne $expected) { throw "$Label journal readback failed." }
    }
    Write-Output "$Label OK. PID=$($State.processId) crashes=$Crashes safeMode=$SafeMode marker=$Applied active=$active"
}

function Test-ProcessHistory {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        $index = & $machineDotnet $cli process-history | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0 -or $index.error) { throw "History index failed: $($index.error)" }
        if ($index.history.Count -gt 0) { break }
        Start-Sleep -Milliseconds 500
    } while ([DateTime]::UtcNow -lt $deadline)
    if (!$index.history.Count) { throw 'No process history window.' }
    $id = $index.history[0].id
    $detail = & $machineDotnet $cli process-history $id | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $detail.window.slot.id -ne $id -or $detail.window.slot.windowMs -le 0 -or
        $null -eq $detail.window.processes -or $detail.window.processes.Count -gt 10) { throw 'Invalid history detail.' }
    Write-Output "Service process history OK: $id, $($detail.window.processes.Count) processes."
}

function Restart-AfterCrash($State) {
    $process = Get-Process -Id $State.processId
    try {
        $null = $process.Handle
        $registered = Get-AdaptiveOSService
        if ($registered.ProcessId -ne $process.Id -or $registered.StartName -ne 'LocalSystem') {
            throw 'Service PID changed before the crash test.'
        }
        $process.Kill()
        if (-not $process.WaitForExit(5000)) { throw 'Service process did not terminate.' }
        Wait-ServiceSample -PreviousPid $State.processId
    }
    finally { $process.Dispose() }
}

function Test-PipeAccessRules {
    $access = [IO.Pipes.PipeAccessRights]'ReadData, WriteData, ReadAttributes, ReadPermissions, Synchronize'
    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', 'AdaptiveOS', $access, 'None', 'Identification', 'None')
    try {
        $pipe.Connect(5000)
        $acl = if ($PSVersionTable.PSEdition -eq 'Desktop') {
            $pipe.GetAccessControl()
        } else {
            [IO.Pipes.PipesAclExtensions]::GetAccessControl($pipe)
        }
        $rules = @($acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]))
        $allows = @($rules | Where-Object { $_.AccessControlType -eq 'Allow' })
        $denies = @($rules | Where-Object { $_.AccessControlType -eq 'Deny' })
        if ($rules.Count -ne 3 -or $allows.Count -ne 2 -or $denies.Count -ne 1 -or
            $acl.GetOwner([Security.Principal.SecurityIdentifier]).Value -ne 'S-1-5-18' -or
            $denies[0].IdentityReference.Value -ne 'S-1-5-2' -or $denies[0].PipeAccessRights -ne 'FullControl' -or
            -not ($allows | Where-Object { $_.IdentityReference.Value -eq 'S-1-5-18' -and $_.PipeAccessRights -eq 'FullControl' }) -or
            -not ($allows | Where-Object { $_.IdentityReference.Value -eq 'S-1-5-4' -and $_.PipeAccessRights -eq $access })) {
            throw 'Unexpected named pipe ACL.'
        }
        Write-Output 'Pipe ACL: LocalSystem owner and full control, interactive read/write, network denied.'
    }
    finally { $pipe.Dispose() }
}

function Test-LimitedClient {
    # Launch the signed-in user with a non-elevated token, even though this script is elevated.
    $task = 'AdaptiveOS-Validation-' + [Guid]::NewGuid().ToString('N')
    $log = Join-Path ([IO.Path]::GetTempPath()) "$task.txt"
    $command = @'
$ErrorActionPreference = 'Stop'
try {
    $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
    if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Token is elevated.' }
    $status = & '__DOTNET__' '__CLI__' service-status | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $status.error -or -not $status.state.processId) { throw 'Status denied.' }
    $history = & '__DOTNET__' '__CLI__' process-history | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $history.error -ne 'access-denied') { throw 'Machine-wide history was not denied.' }
    $candidates = & '__DOTNET__' '__CLI__' process-candidates | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $candidates.error -ne 'access-denied') { throw 'Candidate preview was not denied.' }
    $priority = & '__DOTNET__' '__CLI__' process-lower-priority 1 1 | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $priority.error -ne 'access-denied') { throw 'Worker priority change was not denied.' }
    $automatic = & '__DOTNET__' '__CLI__' build-throttle on | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $automatic.error -ne 'access-denied') { throw 'Automatic mode change was not denied.' }
    $restore = & '__DOTNET__' '__CLI__' restore-all | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $restore.error -ne 'access-denied') { throw 'Restore was not denied.' }
    $apply = & '__DOTNET__' '__CLI__' service-validation apply | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $apply.error -ne 'access-denied') { throw 'Mutation was not denied.' }
    try {
        $file = [IO.File]::Open('__SERVICE__', 'Open', 'Write')
        $file.Dispose()
        throw 'Service runtime configuration is writable without elevation.'
    }
    catch [UnauthorizedAccessException] { }
    $result = 'Limited client: status allowed, mutation and runtime configuration write denied.'
}
catch { $result = 'Limited client failed: ' + $_ }
[IO.File]::WriteAllText('__LOG__.new', $result)
[IO.File]::Move('__LOG__.new', '__LOG__')
'@
    $command = $command.Replace('__DOTNET__', $machineDotnet.Replace("'", "''")).Replace('__CLI__', $cli.Replace("'", "''"))
    $configuration = Join-Path $installPath 'AdaptiveOS.Service.runtimeconfig.json'
    $command = $command.Replace('__SERVICE__', $configuration.Replace("'", "''")).Replace('__LOG__', $log.Replace("'", "''"))
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    try {
        $principal = New-ScheduledTaskPrincipal -UserId $identity.Name -LogonType Interactive -RunLevel Limited
        $powershell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
        $action = New-ScheduledTaskAction -Execute $powershell -Argument "-NoProfile -NonInteractive -EncodedCommand $encoded"
        $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
        Register-ScheduledTask -TaskName $task -Action $action -Principal $principal -Settings $settings | Out-Null
        Start-ScheduledTask -TaskName $task
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        while (-not (Test-Path -LiteralPath $log)) {
            if ([DateTime]::UtcNow -ge $deadline) {
                $state = (Get-ScheduledTask -TaskName $task).State
                $run = Get-ScheduledTaskInfo -TaskName $task
                $resultCode = '0x{0:X8}' -f $run.LastTaskResult
                throw "Limited client did not report. Task state=$state, result=$resultCode, last run=$($run.LastRunTime). Run as Administrator from the signed-in desktop account."
            }
            Start-Sleep -Milliseconds 200
        }
        $result = Get-Content -LiteralPath $log -Raw
        if ($result -ne 'Limited client: status allowed, mutation and runtime configuration write denied.') { throw $result }
        Write-Output $result
    }
    finally {
        $identity.Dispose()
        if (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue) {
            Unregister-ScheduledTask -TaskName $task -Confirm:$false
        }
        foreach ($path in $log, "$log.new") {
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
        }
    }
}

$installed = $false
try {
    & "$PSScriptRoot\Install-AdaptiveOS.ps1" -ServiceOnly
    $installed = $true
    $registered = Get-AdaptiveOSService
    $registered | Select-Object Name, StartName, StartMode, State, ProcessId, PathName | Format-List
    if ($registered.StartName -ne 'LocalSystem' -or $registered.StartMode -ne 'Auto') {
        throw 'Unexpected production service registration.'
    }
    $state = Wait-ServiceSample
    Test-ProcessHistory
    Invoke-ServiceCli -Command 'process-candidates' -ExpectedError 'foreground-unavailable'
    if ($MeasureIdle) {
        # Hold the original handle so a service restart cannot become another process's measurement.
        $serviceProcess = [Diagnostics.Process]::GetProcessById($state.processId)
        try {
            $null = $serviceProcess.Handle
            Write-Output 'Measuring installed service CPU for 60 seconds. Leave the desktop idle.'
            $beforeCpu = $serviceProcess.TotalProcessorTime
            $timer = [Diagnostics.Stopwatch]::StartNew()
            Start-Sleep -Seconds 60
            $elapsedMs = $timer.Elapsed.TotalMilliseconds
            if ($serviceProcess.HasExited -or (Get-AdaptiveOSService).ProcessId -ne $state.processId) {
                throw 'Service restarted during idle measurement.'
            }
            $cpuMs = ($serviceProcess.TotalProcessorTime - $beforeCpu).TotalMilliseconds
            Write-Output ('Service idle: elapsedMs={0:F1} cpuMs={1:F3} percentOneCpu={2:F3}' -f
                $elapsedMs, $cpuMs, (100 * $cpuMs / $elapsedMs))
        }
        finally { $serviceProcess.Dispose() }
    }
    if ($null -ne $state.validationApplied) { throw 'Validation is exposed in the production installation.' }
    $state | ConvertTo-Json -Depth 4 -Compress
    Invoke-ServiceCli -Command 'service-validation', 'apply' -ExpectedError 'validation-disabled'
    & "$PSScriptRoot\Uninstall-AdaptiveOS.ps1"
    $installed = $false

    & "$PSScriptRoot\Install-AdaptiveOS.ps1" -Validation -ServiceOnly
    $installed = $true
    Assert-ServiceState (Wait-ServiceSample) 0 $false $false 'Initial read'
    Test-PipeAccessRules
    Test-LimitedClient
    $applied = Invoke-ServiceCli -Command 'service-validation', 'apply'
    Assert-ServiceState $applied 0 $false $true 'Apply and read back'
    $restarted = Restart-AfterCrash $applied
    Assert-ServiceState $restarted 1 $false $true 'SCM restart and reconcile'
    Assert-ServiceState (Invoke-ServiceCli -Command 'service-validation', 'restore') 1 $false $false 'Explicit restore and read back'

    $applied = Invoke-ServiceCli -Command 'service-validation', 'apply'
    Assert-ServiceState $applied 1 $false $true 'Reapply and read back'
    $restarted = Restart-AfterCrash $applied
    Assert-ServiceState $restarted 2 $false $true 'Second crash'
    $safe = Restart-AfterCrash $restarted
    Assert-ServiceState $safe 3 $true $false 'Third crash and automatic restore'
    Invoke-ServiceCli -Command 'service-validation', 'apply' -ExpectedError 'safe-mode'
    Invoke-ServiceCli -Command 'process-lower-priority', '1', '1' -ExpectedError 'safe-mode'
    Invoke-ServiceCli -Command 'build-throttle', 'on' -ExpectedError 'safe-mode'
    Stop-AdaptiveOSService
    Start-AdaptiveOSService
    Assert-ServiceState (Wait-ServiceSample) 3 $true $false 'Safe mode persists after clean restart'
    Assert-ServiceState (Invoke-ServiceCli -Command 'service-reset-safe-mode') 0 $false $false 'Manual safe mode reset'

    Assert-ServiceState (Invoke-ServiceCli -Command 'service-validation', 'apply') 0 $false $true 'Active entry before uninstall'
    & "$PSScriptRoot\Uninstall-AdaptiveOS.ps1"
    $installed = $false
    if ((Get-AdaptiveOSService) -or (Test-Path -LiteralPath $installPath)) { throw 'Uninstall did not complete.' }
    Write-Output 'CORE-03 service validation passed.'
}
finally {
    if ($installed) { & "$PSScriptRoot\Uninstall-AdaptiveOS.ps1" }
}
