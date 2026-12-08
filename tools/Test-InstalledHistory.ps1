# SPDX-License-Identifier: GPL-3.0-or-later
# Compare the visible WPF table with the installed service in the current desktop session.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Service-Setup.ps1"
Assert-AdaptiveOSAdministrator
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$cli = Join-Path $PSScriptRoot '..\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.dll'

function Read-Service([string[]]$Command) {
    $json = & $machineDotnet $cli @Command
    if ($LASTEXITCODE -ne 0) { throw "Service request failed: $json" }
    $json | ConvertFrom-Json
}

function Find-Control($Parent, [string]$Id, $Scope = [System.Windows.Automation.TreeScope]::Descendants) {
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    $Parent.FindFirst($Scope, $condition)
}

# A fresh installation needs two 15-second windows before an older interval can be selected.
$deadline = [DateTime]::UtcNow.AddSeconds(60)
do {
    $session = (Read-Service 'session-status').session
    $slots = (Read-Service 'process-history').history
    if ($session.agentProcessId -and $slots.Count -ge 2) { break }
    Start-Sleep -Milliseconds 800
} while ([DateTime]::UtcNow -lt $deadline)
if (-not $session.agentProcessId -or $slots.Count -lt 2) { throw 'No Agent or insufficient service history.' }

$byPid = [System.Windows.Automation.PropertyCondition]::new(
    [System.Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$session.agentProcessId)
$root = [System.Windows.Automation.AutomationElement]::RootElement
$windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $byPid)
$window = $windows | Where-Object { $_.Current.AutomationId -eq 'HistoryWindow' } | Select-Object -First 1
if (-not $window) { throw 'Open the process history window from the AdaptiveOS tray icon.' }
$times = Find-Control $window 'HistoryTimes'
$table = Find-Control $window 'HistoryTable'
$refresh = Find-Control $window 'HistoryRefresh'
$refresh.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

$slot = $slots[1]
$label = ([DateTimeOffset]$slot.utc).LocalDateTime.ToString('dd.MM HH:mm:ss')
$itemCondition = [System.Windows.Automation.PropertyCondition]::new(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
$expand = $times.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
$deadline = [DateTime]::UtcNow.AddSeconds(10)
do {
    $expand.Expand()
    $items = $times.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
    $item = $items | Where-Object { $_.Current.Name.StartsWith($label) } | Select-Object -First 1
    if ($item) { break }
    Start-Sleep -Milliseconds 200
} while ([DateTime]::UtcNow -lt $deadline)
if (-not $item) { throw "History selector does not contain $label." }
$item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
$expand.Collapse()
$detail = (Read-Service -Command 'process-history', $slot.id).window
$expected = @($detail.processes | ForEach-Object { [string]$_.pid })
if (-not $expected.Count) { throw 'Selected service window has no measurable processes.' }

$deadline = [DateTime]::UtcNow.AddSeconds(10)
do {
    $grid = $table.GetCurrentPattern([System.Windows.Automation.GridPattern]::Pattern)
    $observed = @()
    for ($row = 0; $row -lt $grid.Current.RowCount; $row++) {
        $cell = $grid.GetItem($row, 1) # PID column
        $observed += [string]$cell.GetCurrentPropertyValue([System.Windows.Automation.ValuePattern]::ValueProperty)
    }
    if (($observed -join ',') -eq ($expected -join ',')) {
        Write-Output "PROC-04 desktop history verified: window=$($slot.id), local=$label, agent=$($session.agentProcessId), PIDs=$($observed -join ',')."
        return
    }
    Start-Sleep -Milliseconds 200
} while ([DateTime]::UtcNow -lt $deadline)
throw "History window $($slot.id) expected PIDs $($expected -join ','), displayed $($observed -join ',')."
