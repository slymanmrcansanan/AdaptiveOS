# SPDX-License-Identifier: GPL-3.0-or-later
# Shared paths and SCM operations for the installer, uninstaller and Acer test.
Add-Type -AssemblyName System.ServiceProcess
$programFiles = [Environment]::GetFolderPath('ProgramFiles')
$installPath = Join-Path $programFiles 'AdaptiveOS'
$serviceDll = Join-Path $installPath 'AdaptiveOS.Service.dll'
$machineDotnet = Join-Path $programFiles 'dotnet\dotnet.exe'
$serviceImage = '"{0}" "{1}"' -f $machineDotnet, $serviceDll
$sc = Join-Path ([Environment]::SystemDirectory) 'sc.exe'

$agentTaskName = 'AdaptiveOS Agent'
$agentPath = Join-Path $installPath 'agent'
$agentExe = Join-Path $agentPath 'AdaptiveOS.Agent.exe'
$scriptHost = Join-Path ([Environment]::SystemDirectory) 'wscript.exe'
$agentTaskArgument = '//B //E:JScript //NoLogo "{0}"' -f (Join-Path $agentPath 'Start-AdaptiveOSAgent.js')

function Get-AdaptiveOSAgentTask {
    Get-ScheduledTask -TaskName $agentTaskName -TaskPath '\' -ErrorAction SilentlyContinue
}

function Register-AdaptiveOSAgentTask {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    try {
        $scheduler = New-Object -ComObject 'Schedule.Service'
        $scheduler.Connect()
        $folder = $scheduler.GetFolder('\')
        $definition = $scheduler.NewTask(0)
        $definition.RegistrationInfo.Description = 'AdaptiveOS desktop observations and panic restore'
        $definition.Principal.UserId = $identity.User.Value
        $definition.Principal.LogonType = 3 # TASK_LOGON_INTERACTIVE_TOKEN
        $definition.Principal.RunLevel = 1 # TASK_RUNLEVEL_HIGHEST
        $definition.Settings.DisallowStartIfOnBatteries = $false
        $definition.Settings.StopIfGoingOnBatteries = $false
        $definition.Settings.ExecutionTimeLimit = 'PT0S'
        $definition.Settings.MultipleInstances = 2 # TASK_INSTANCES_IGNORE_NEW
        $trigger = $definition.Triggers.Create(9) # TASK_TRIGGER_LOGON
        $trigger.UserId = $identity.User.Value
        $action = $definition.Actions.Create(0) # TASK_ACTION_EXEC
        $action.Path = $scriptHost
        $action.Arguments = $agentTaskArgument
        $action.WorkingDirectory = $agentPath

        # TASK_CREATE | TASK_DONT_ADD_PRINCIPAL_ACE keeps the elevated task writable by admins alone.
        $sddl = 'O:BAG:BAD:P(A;;GA;;;SY)(A;;GA;;;BA)'
        $task = $folder.RegisterTaskDefinition($agentTaskName, $definition, 0x12, $identity.User.Value, $null, 3, $sddl)
        $task.Run($null) | Out-Null
    }
    finally { $identity.Dispose() }
}

function Stop-AdaptiveOSAgentTask($task) {
    Disable-ScheduledTask -InputObject $task | Out-Null
    if ((Get-AdaptiveOSAgentTask).State -eq 'Running') {
        Stop-ScheduledTask -InputObject $task
    }

    # Stop any child left by the script host before removing the protected executables.
    foreach ($process in (Get-Process -Name 'AdaptiveOS.Agent' -ErrorAction SilentlyContinue)) {
        try {
            if ($process.Path -ne $agentExe) { continue }
            try { $process.Kill() }
            catch [InvalidOperationException] { if (-not $process.HasExited) { throw } }
            if (-not $process.WaitForExit(5000)) { throw 'AdaptiveOS Agent did not stop.' }
        }
        finally { $process.Dispose() }
    }
}

function Assert-AdaptiveOSAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    try {
        $principal = New-Object Security.Principal.WindowsPrincipal($identity)
        if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -or
            -not [Environment]::Is64BitProcess) {
            throw 'Use 64-bit Windows PowerShell as Administrator.'
        }
    }
    finally { $identity.Dispose() }
}

function Get-AdaptiveOSService {
    Get-CimInstance Win32_Service -Filter "Name='AdaptiveOS'"
}

function Invoke-AdaptiveOSSc {
    & $sc @args
    if ($LASTEXITCODE -ne 0) { throw "sc.exe failed (exit $LASTEXITCODE): $args" }
}

function Start-AdaptiveOSService {
    $controller = New-Object System.ServiceProcess.ServiceController('AdaptiveOS')
    try {
        $controller.Start()
        $controller.WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
    }
    finally { $controller.Dispose() }
}

function Stop-AdaptiveOSService {
    $controller = New-Object System.ServiceProcess.ServiceController('AdaptiveOS')
    try {
        if ($controller.Status -eq 'StartPending') {
            try { $controller.WaitForStatus('Running', [TimeSpan]::FromSeconds(30)) }
            catch {
                $controller.Refresh()
                if ($controller.Status -ne 'Stopped') { throw }
            }
        }
        if ($controller.Status -notin @('Stopped', 'StopPending')) {
            Invoke-AdaptiveOSSc stop AdaptiveOS | Out-Null
        }
        $controller.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
    }
    finally { $controller.Dispose() }
}
