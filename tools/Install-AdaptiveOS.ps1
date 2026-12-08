# SPDX-License-Identifier: GPL-3.0-or-later
[CmdletBinding()]
param([switch]$Validation, [switch]$ServiceOnly)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Service-Setup.ps1"
Assert-AdaptiveOSAdministrator

if ((Get-AdaptiveOSService) -or (Get-AdaptiveOSAgentTask) -or (Test-Path -LiteralPath $installPath)) {
    throw 'An AdaptiveOS service, agent task, or install directory already exists. Finish removing that installation first.'
}
if (-not (Test-Path -LiteralPath $machineDotnet -PathType Leaf)) {
    throw 'Install the machine-wide 64-bit .NET 10 Runtime before installing the service.'
}
$runtimes = & $machineDotnet --list-runtimes
if ($LASTEXITCODE -ne 0 -or -not ($runtimes -match '^Microsoft\.NETCore\.App 10\.')) {
    throw 'Install the machine-wide 64-bit .NET 10 Runtime before installing the service.'
}

if (-not $ServiceOnly -and -not ($runtimes -match '^Microsoft\.WindowsDesktop\.App 10\.')) {
    throw 'Install the machine-wide 64-bit .NET 10 Desktop Runtime before installing the agent.'
}

$registered = $false
$created = $false
$stagingPath = Join-Path $programFiles ('AdaptiveOS-' + [Guid]::NewGuid().ToString('N'))
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $sdk = if (Test-Path -LiteralPath '.\.tools\dotnet\dotnet.exe') {
        '.\.tools\dotnet\dotnet.exe'
    } else {
        (Get-Command dotnet -CommandType Application).Source
    }

    $projects = @('AdaptiveOS.Service')
    if (-not $ServiceOnly) { $projects += 'AdaptiveOS.Agent' }
    foreach ($project in $projects) {
        & $sdk restore "src/$project" --source . -m:1
        if ($LASTEXITCODE -ne 0) { throw "Restore failed for $project." }
    }

    # Publish into a private directory and expose the complete installation in one rename.
    $acl = New-Object Security.AccessControl.DirectorySecurity
    $acl.SetSecurityDescriptorSddlForm('D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;RC;;;OW)')
    if ($PSVersionTable.PSEdition -eq 'Desktop') {
        [IO.Directory]::CreateDirectory($stagingPath, $acl) | Out-Null
    } else {
        [IO.FileSystemAclExtensions]::CreateDirectory($acl, $stagingPath) | Out-Null
    }
    foreach ($project in $projects) {
        $destination = if ($project -eq 'AdaptiveOS.Agent') { Join-Path $stagingPath 'agent' } else { $stagingPath }
        $useAppHost = ($project -eq 'AdaptiveOS.Agent').ToString().ToLowerInvariant()
        $publish = @(
            'publish', "src/$project", '-c', 'Release', '--no-restore', '-m:1', '--self-contained', 'false',
            "-p:UseAppHost=$useAppHost", '-p:CreateHardLinksForPublishFilesIfPossible=false',
            '-p:CreateSymbolicLinksForPublishFilesIfPossible=false', '-o', $destination
        )
        & $sdk @publish
        if ($LASTEXITCODE -ne 0) { throw "Publish failed for $project." }
    }
    if (-not $ServiceOnly) {
        $launcher = 'Start-AdaptiveOSAgent.js'
        $installedLauncher = Join-Path (Join-Path $stagingPath 'agent') $launcher
        [IO.File]::WriteAllBytes($installedLauncher, [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot $launcher)))
    }
    New-Item -ItemType Directory -Path (Join-Path $stagingPath 'data') | Out-Null
    if (-not $ServiceOnly -and -not $Validation) {
        [IO.File]::WriteAllText((Join-Path $stagingPath 'data\show-history-once'), '')
    }
    [IO.Directory]::Move($stagingPath, $installPath)
    $created = $true

    $mode = if ($Validation) { '--validation-service' } else { '--service' }
    $startup = if ($Validation) { 'Manual' } else { 'Automatic' }
    $controller = New-Service -Name AdaptiveOS -BinaryPathName "$serviceImage $mode" -StartupType $startup -Description 'AdaptiveOS system telemetry and journal recovery'
    $registered = $true
    $controller.Dispose()
    Invoke-AdaptiveOSSc failure AdaptiveOS reset= 86400 actions= restart/1000/restart/1000/restart/1000
    Start-AdaptiveOSService
    if (-not $ServiceOnly) { Register-AdaptiveOSAgentTask }
    Write-Output "AdaptiveOS started ($mode)."
}
catch {
    try {
        if ($registered) { & "$PSScriptRoot\Uninstall-AdaptiveOS.ps1" }
        elseif ($created) { Remove-Item -LiteralPath $installPath -Recurse -Force }
    }
    catch { Write-Warning "Install cleanup failed: $_" }
    throw
}
finally {
    Pop-Location
    if (Test-Path -LiteralPath $stagingPath) { Remove-Item -LiteralPath $stagingPath -Recurse -Force }
}
