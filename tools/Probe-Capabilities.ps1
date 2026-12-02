# SPDX-License-Identifier: GPL-3.0-or-later
# Optional, one-shot CIM probe. Run in the token to be tested.
$ErrorActionPreference = 'Stop'
$who = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
$classes = 'AcerGamingFunction', 'AcerBiosConfigurationTool', 'MSAcpi_ThermalZoneTemperature',
    'KernelThermalPolicyChange', 'KernelThermalConstraintChange'
foreach ($name in $classes) {
    $row = [ordered]@{
        utc = [DateTimeOffset]::UtcNow.ToString('o')
        elevated = $who.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        className = $name
        schemaStatus = 'unknown'
        methodCount = $null
        instanceStatus = 'not-probed'
        instanceCount = $null
    }
    try {
        $schema = Get-CimClass -Namespace root\wmi -ClassName $name -OperationTimeoutSec 10
        $row.schemaStatus = 'present'
        $row.methodCount = @($schema.CimClassMethods).Count
    } catch { $row.schemaStatus = $_.Exception.Message.Trim() }
    if ($row.schemaStatus -eq 'present' -and $name -in 'AcerGamingFunction', 'MSAcpi_ThermalZoneTemperature') {
        try {
            $items = @(Get-CimInstance -Namespace root\wmi -ClassName $name -OperationTimeoutSec 10)
            $row.instanceStatus = 'ok'
            $row.instanceCount = $items.Count
        } catch {
            $row.instanceStatus = $_.Exception.Message.Trim()
            $row['cimStatusCode'] = $_.Exception.StatusCode
        }
    }
    [pscustomobject]$row | ConvertTo-Json -Compress
}
