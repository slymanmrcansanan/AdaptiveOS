# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Service-Setup.ps1"
Assert-AdaptiveOSAdministrator

$registered = Get-AdaptiveOSService
$agentTask = Get-AdaptiveOSAgentTask
if (-not $registered -and -not $agentTask -and -not (Test-Path -LiteralPath $installPath)) { return }
if ($registered -and ($registered.StartName -ne 'LocalSystem' -or
    $registered.PathName -notin @("$serviceImage --service", "$serviceImage --validation-service"))) {
    throw 'Refusing to remove a service with an unexpected registration.'
}

if ($agentTask -and (@($agentTask.Actions).Count -ne 1 -or $agentTask.Actions[0].Execute -ne $scriptHost -or
    $agentTask.Actions[0].Arguments -ne $agentTaskArgument -or $agentTask.Actions[0].WorkingDirectory -ne $agentPath)) {
    throw 'Refusing to remove an agent task with an unexpected action.'
}

# Validate the installation before executing its recovery code with administrator rights.
$root = Get-Item -LiteralPath $installPath -Force
$acl = Get-Acl -LiteralPath $installPath
$allowed = @{
    'S-1-5-18' = [Security.AccessControl.FileSystemRights]::FullControl
    'S-1-5-32-544' = [Security.AccessControl.FileSystemRights]::FullControl
    'S-1-3-4' = [Security.AccessControl.FileSystemRights]::ReadPermissions
}
$inheritance = [Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
$rules = @($acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]))
$unexpectedRules = $rules | Where-Object {
    $_.AccessControlType -ne 'Allow' -or $_.FileSystemRights -ne $allowed[$_.IdentityReference.Value] -or
    $_.InheritanceFlags -ne $inheritance -or
    $_.PropagationFlags -ne 'None'
}
if ($root.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or -not $acl.AreAccessRulesProtected -or
    $rules.Count -ne $allowed.Count -or $unexpectedRules) {
    throw 'Unexpected AdaptiveOS installation permissions. Review the installation before removing it.'
}

if ($agentTask) { Stop-AdaptiveOSAgentTask $agentTask }

if ($registered) {
    # Do not let SCM race the offline restore with an automatic restart.
    Set-Service -Name AdaptiveOS -StartupType Disabled
    Stop-AdaptiveOSService
}
& $machineDotnet $serviceDll --restore-offline
if ($LASTEXITCODE -ne 0) { throw 'Journal recovery failed. The installation and its journal were preserved.' }

if ($registered) {
    Invoke-AdaptiveOSSc delete AdaptiveOS
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    while (Get-AdaptiveOSService) {
        if ([DateTime]::UtcNow -ge $deadline) {
            throw 'SCM deletion is pending. Close services.msc and retry removal.'
        }
        Start-Sleep -Milliseconds 200
    }
}
if ($agentTask) { Unregister-ScheduledTask -InputObject $agentTask -Confirm:$false }
Remove-Item -LiteralPath $installPath -Recurse -Force
Write-Output 'AdaptiveOS journal restored and installation removed.'
