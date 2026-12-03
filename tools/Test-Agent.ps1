# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param([switch]$ObserveHistory)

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

if (-not ('AdaptiveOS.Validation.AgentHotKeyWindow' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace AdaptiveOS.Validation
{
    public static class AgentHotKeyWindow
    {
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private delegate bool WindowCallback(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, UIntPtr length,
            [Out] StringBuilder text, uint flags, uint timeout, out UIntPtr result);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

        [DllImport("user32.dll", EntryPoint = "PostMessageW", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);

        public static IntPtr FindEventWindow(uint agentProcessId)
        {
            const string eventWindowName = "AdaptiveOS desktop events";
            IntPtr match = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr unused)
            {
                uint owner;
                if (GetWindowThreadProcessId(window, out owner) == 0 || owner != agentProcessId)
                    return true;

                // Read the name directly because the hidden window has no caption bar.
                var text = new StringBuilder(eventWindowName.Length + 2);
                UIntPtr copied;
                IntPtr status = SendMessageTimeout(window, 0x000D, new UIntPtr((uint)text.Capacity),
                    text, 0x0002, 250, out copied); // WM_GETTEXT, SMTO_ABORTIFHUNG.
                if (status == IntPtr.Zero || text.ToString() != eventWindowName)
                    return true;

                match = window;
                return false;
            }, IntPtr.Zero);
            return match;
        }

        public static void PostPanicHotKey(IntPtr window)
        {
            if (!PostMessage(window, 0x0312, new IntPtr(1), new IntPtr(0x00520007)))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to post the Agent panic hotkey.");
        }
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

    $window = [AdaptiveOS.Validation.AgentHotKeyWindow]::FindEventWindow($session.agentProcessId)
    if ($window -eq [IntPtr]::Zero) {
        throw "Agent event window unavailable for PID $($session.agentProcessId) in session $($session.sessionId)."
    }
    if (-not (Invoke-AgentCli -Command 'service-validation', 'apply').state.validationApplied) {
        throw 'Could not reapply validation marker.'
    }
    # Exercise the installed agent's WM_HOTKEY handler without sending keyboard input.
    [AdaptiveOS.Validation.AgentHotKeyWindow]::PostPanicHotKey($window)

    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    while ((Invoke-AgentCli 'service-status').state.activeEntries -ne 0) {
        if ([DateTime]::UtcNow -ge $deadline) { throw 'Panic hotkey did not clear the active journal entry.' }
        Start-Sleep -Milliseconds 200
    }
    Assert-Restored
    Write-Output 'Agent WM_HOTKEY rollback verified against the journal and marker.'

    if ($ObserveHistory) {
        $deadline = [DateTime]::UtcNow.AddSeconds(60)
        do {
            $index = (Invoke-AgentCli 'process-history').history
            if ($index.Count -ge 2) { break }
            Start-Sleep -Seconds 1
        } while ([DateTime]::UtcNow -lt $deadline)
        if ($index.Count -lt 2) { throw 'Two history windows were not collected.' }
        $slot = $index[1]
        $detail = (Invoke-AgentCli -Command 'process-history', $slot.id).window
        $local = ([DateTimeOffset]$slot.utc).LocalDateTime.ToString('HH:mm:ss')
        Write-Host "Tepsi menüsünden Süreç yükü geçmişi penceresini açın. Listede $local saatini seçin."
        $entered = Read-Host 'Tabloda gördüğünüz bir PID yazıp Enter tuşuna basın'
        $observedPid = 0
        if (-not [int]::TryParse($entered, [ref]$observedPid) -or $observedPid -notin $detail.processes.pid) {
            throw "Observed PID did not match history window $($slot.id)."
        }
        Write-Output "PROC-04 desktop history verified: window=$($slot.id), UTC=$($slot.utc), PID=$observedPid."
    }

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
