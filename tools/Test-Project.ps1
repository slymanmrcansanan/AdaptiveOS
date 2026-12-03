# SPDX-License-Identifier: GPL-3.0-or-later
# Verify the solution with the SDK selected for this workspace.
[CmdletBinding()]
param([switch]$WithMeasurements, [switch]$WithService, [switch]$RecordRevision)

$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    if ($WithMeasurements -or $WithService -or $RecordRevision) {
        $revision = git rev-parse HEAD
        if ($LASTEXITCODE -ne 0) { throw 'Git revision unavailable.' }
        Write-Output "Revision $revision"
        $workingTree = git status --short
        if ($LASTEXITCODE -ne 0) { throw 'Git working-tree status unavailable.' }
        if ($workingTree) {
            Write-Output 'Working-tree changes'
            Write-Output $workingTree
        }
    }

    $sdk = if (Test-Path -LiteralPath '.\.tools\dotnet\dotnet.exe') {
        '.\.tools\dotnet\dotnet.exe'
    } else {
        (Get-Command dotnet -CommandType Application).Source
    }
    & $sdk --version
    if ($LASTEXITCODE -ne 0) { throw 'Compatible .NET SDK unavailable.' }

    & $sdk restore AdaptiveOS.sln --source .
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    & $sdk build AdaptiveOS.sln -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }

    & $sdk run --project tests/AdaptiveOS.Core.Tests -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
    & $sdk run --project tests/AdaptiveOS.Windows.Tests -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Windows tests failed.' }
    & $sdk run --project src/AdaptiveOS.Cli -c Release --no-build -- sample
    if ($LASTEXITCODE -ne 0) { throw 'Telemetry sample failed.' }

    if ($WithService) {
        Write-Output 'CORE-03 Windows service and IPC'
        & "$PSScriptRoot\Test-Service.ps1"
        Write-Output 'CORE-04 desktop agent and panic restore'
        & "$PSScriptRoot\Test-Agent.ps1"
    }

    if ($WithMeasurements) {
        Write-Output 'Monitor resource usage'
        & "$PSScriptRoot\Measure-Monitor.ps1" -Intervals 18
        Write-Output 'Telemetry comparison with Windows counters'
        & "$PSScriptRoot\Compare-Telemetry.ps1" -Intervals 7
        Write-Output 'Acer validation passed.'
    }
}
finally {
    Pop-Location
}
