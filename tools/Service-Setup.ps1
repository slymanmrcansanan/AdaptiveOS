# SPDX-License-Identifier: GPL-3.0-or-later
# Shared paths and SCM operations for the installer, uninstaller and Acer test.
$programFiles = [Environment]::GetFolderPath('ProgramFiles')
$installPath = Join-Path $programFiles 'AdaptiveOS'
$serviceDll = Join-Path $installPath 'AdaptiveOS.Service.dll'
$machineDotnet = Join-Path $programFiles 'dotnet\dotnet.exe'
$serviceImage = '"{0}" "{1}"' -f $machineDotnet, $serviceDll
$sc = Join-Path ([Environment]::SystemDirectory) 'sc.exe'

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
