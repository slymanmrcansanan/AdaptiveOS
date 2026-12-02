# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Service-Setup.ps1"
Assert-AdaptiveOSAdministrator
$cli = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.dll'))
$data = Join-Path $installPath 'data'

function Invoke-AgentCli([string[]]$Command) {
    $json = & $machineDotnet $cli @Command
    if ($LASTEXITCODE -ne 0) { throw "Command $Command failed: $json" }
    $response = $json | ConvertFrom-Json
    if ($response.error) { throw "Command $Command failed: $json" }
    $response
}

function Assert-Restored {
    $state = (Invoke-AgentCli 'service-status').state
    $journal = Get-Content -LiteralPath (Join-Path $data 'journal.json') -Raw | ConvertFrom-Json
    if ($state.activeEntries -ne 0 -or $state.conflicts -ne 0 -or $state.validationApplied -ne $false -or
        $journal.entries[-1].state -ne 'reverted' -or (Test-Path -LiteralPath (Join-Path $data 'validation-marker'))) {
        throw 'Journal or marker readback did not confirm restore.'
    }
}

if (-not ('AdaptiveOS.Validation.AgentWindow' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace AdaptiveOS.Validation
{
    public static class AgentWindow
    {
        [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        public static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
        [DllImport("user32.dll", EntryPoint = "PostMessageW", ExactSpelling = true, SetLastError = true)]
        public static extern bool PostMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);
    }
}
'@
}

$installed = $false
try {
    & "$PSScriptRoot\Install-AdaptiveOS.ps1" -Validation
    $installed = $true
    $task = Get-AdaptiveOSAgentTask
    if (-not $task -or $task.Principal.RunLevel -ne 'Highest' -or $task.Principal.LogonType -ne 'Interactive' -or
        $task.Triggers[0].CimClass.CimClassName -ne 'MSFT_TaskLogonTrigger') {
        throw 'Unexpected agent logon task.'
    }

    $scheduler = New-Object -ComObject 'Schedule.Service'
    $scheduler.Connect()
    $registeredTask = $scheduler.GetFolder('\').GetTask($agentTaskName)
    $security = [Security.AccessControl.RawSecurityDescriptor]::new($registeredTask.GetSecurityDescriptor(5))
    $taskSids = @($security.DiscretionaryAcl | ForEach-Object { $_.SecurityIdentifier.Value })
    if ($security.Owner.Value -ne 'S-1-5-32-544' -or $taskSids.Count -ne 2 -or
        'S-1-5-18' -notin $taskSids -or 'S-1-5-32-544' -notin $taskSids) {
        throw 'Unexpected elevated task permissions.'
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        $session = (Invoke-AgentCli 'session-status').session
        if ($session.observation.foregroundProcessId -and $null -ne $session.observation.idleMs) { break }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $deadline)
    if (-not $session.observation.hotKeyRegistered -or -not $session.observation.foregroundProcessId -or
        $null -eq $session.observation.idleMs) {
        $taskInfo = Get-ScheduledTaskInfo -InputObject $task
        throw "Agent observation unavailable or hotkey not registered. Task result: $($taskInfo.LastTaskResult)"
    }
    $process = Get-Process -Id $session.agentProcessId
    try {
        if ($process.Path -ne $agentExe -or $process.SessionId -ne $session.sessionId) {
            throw 'The session observation did not come from the installed agent.'
        }
    }
    finally { $process.Dispose() }
    Write-Output ('Agent logon task and initial session observation verified. ' + ($session | ConvertTo-Json -Depth 4 -Compress))

    if (-not (Invoke-AgentCli -Command 'service-validation', 'apply').state.validationApplied) {
        throw 'Could not apply validation marker.'
    }
    Invoke-AgentCli 'restore-all' | Out-Null
    Assert-Restored
    Write-Output 'CLI restore-all verified against the journal and marker.'

    if (-not (Invoke-AgentCli -Command 'service-validation', 'apply').state.validationApplied) {
        throw 'Could not reapply validation marker.'
    }
    # Exercise the installed agent's actual WM_HOTKEY handler without sending input to the desktop.
    $hwnd = [AdaptiveOS.Validation.AgentWindow]::FindWindow($null, 'AdaptiveOS desktop events')
    [uint32]$windowPid = 0
    if ($hwnd -eq [IntPtr]::Zero -or
        -not [AdaptiveOS.Validation.AgentWindow]::GetWindowThreadProcessId($hwnd, [ref]$windowPid) -or
        $windowPid -ne $session.agentProcessId) { throw 'Agent event window unavailable.' }
    if (-not [AdaptiveOS.Validation.AgentWindow]::PostMessage($hwnd, 0x0312, [IntPtr]1, [IntPtr]0x00520007)) {
        throw 'Unable to exercise panic hotkey dispatch.'
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    while ((Invoke-AgentCli 'service-status').state.activeEntries -ne 0) {
        if ([DateTime]::UtcNow -ge $deadline) { throw 'Panic hotkey did not clear the active journal entry.' }
        Start-Sleep -Milliseconds 200
    }
    Assert-Restored
    Write-Output 'Agent WM_HOTKEY rollback verified against the journal and marker.'

    & "$PSScriptRoot\Uninstall-AdaptiveOS.ps1"
    $installed = $false
    if ((Get-AdaptiveOSAgentTask) -or (Get-AdaptiveOSService) -or (Test-Path -LiteralPath $installPath)) {
        throw 'Agent or service uninstall did not complete.'
    }
    Write-Output 'CORE-04 automated agent validation passed.'
}
finally {
    if ($installed) { & "$PSScriptRoot\Uninstall-AdaptiveOS.ps1" }
}
