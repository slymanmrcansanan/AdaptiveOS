# SPDX-License-Identifier: GPL-3.0-or-later
# Run in an interactive Windows session after a Release build. Only the isolated fixture handles Apply.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$build = Join-Path $PSScriptRoot '..\src\AdaptiveOS.Agent\bin\Release\net10.0-windows'
$tempRoot = (Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$fixtureName = 'AdaptiveOS-WindowTest-' + [Guid]::NewGuid().ToString('N')
$fixture = [IO.Directory]::CreateDirectory((Join-Path $tempRoot $fixtureName)).FullName
$process = $null

function Find-Control($parent, $property, $value) {
    $condition = [Windows.Automation.PropertyCondition]::new($property, $value)
    $parent.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}

function Wait-For($description, [scriptblock]$read) {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        if ($process.HasExited) { throw "Fixture exited with $($process.ExitCode) while waiting for $description" }
        try { $value = & $read; if ($value) { return $value } }
        catch [Windows.Automation.ElementNotAvailableException] { }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $description"
}

function Invoke-Button($button) {
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Select-App($label) {
    $list = Find-Control $window $byId 'InstalledApps'
    $row = Find-Control $list $byName $label
    $row.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

try {
    # Copy only the managed app and its host files. Never copy the production removal script.
    foreach ($name in 'AdaptiveOS.Agent.exe','AdaptiveOS.Agent.dll','AdaptiveOS.Agent.runtimeconfig.json',
        'AdaptiveOS.Agent.deps.json','AdaptiveOS.Core.dll') {
        Copy-Item -LiteralPath (Join-Path $build $name) -Destination $fixture
    }
    $backend = @'
param($Action)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
if ($Action -eq 'Apply') {
    $request = [Console]::In.ReadToEnd() | ConvertFrom-Json
    if ($request.Items.Count -ne 1 -or $request.Items[0].Family -ne 'fixture' -or
        $request.Items[0].Source -ne 'fixture-installer') { throw 'Unexpected selection' }
    $answer = @{ Status='complete'; Results=@(@{ Family='fixture'; State='submitted'; Removed=$false; Error='' }) }
} else {
    $items = @(@{ Label='Fixture Protected'; Kind='Desktop'; Family='blocked'; FullName='blocked-v1';
        State='protected'; Reason='protected'; Eligible=$false })
    $missing = @()
    if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'unreadable')) { $missing = @('Desktop') }
    elseif (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'removed'))) {
        $items += @{ Label='Fixture Editor'; Kind='Desktop'; Family='fixture'; FullName='fixture-v1';
            State='installed'; Eligible=$true; Recovery='fixture-installer' }
    }
    $answer = @{ Administrator=$true; Items=$items; Unavailable=$missing }
}
ConvertTo-Json -InputObject $answer -Depth 5 -Compress
'@
    [IO.File]::WriteAllText((Join-Path $fixture 'Debloat.ps1'), $backend)
    $process = Start-Process -FilePath (Join-Path $fixture 'AdaptiveOS.Agent.exe') -ArgumentList '--debloat' -PassThru -WindowStyle Hidden
    $byId = [Windows.Automation.AutomationElement]::AutomationIdProperty
    $byName = [Windows.Automation.AutomationElement]::NameProperty
    $pidCondition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
    $desktop = [Windows.Automation.AutomationElement]::RootElement
    $window = Wait-For 'apps window' { $desktop.FindFirst([Windows.Automation.TreeScope]::Children, $pidCondition) }
    $null = Wait-For 'loaded inventory' { (Find-Control $window $byId 'RefreshApps').Current.IsEnabled }
    $remove = Find-Control $window $byId 'RemoveSelection'
    $reason = Find-Control $window $byId 'RemovalReason'
    Select-App 'Fixture Protected'
    $null = Wait-For 'protected reason and disabled action' { !$remove.Current.IsEnabled -and $reason.Current.Name -like '*koruma listesinde*' }
    Select-App 'Fixture Editor'
    $null = Wait-For 'eligible action' { $remove.Current.IsEnabled }
    Invoke-Button $remove
    $confirm = Wait-For 'confirmation in fixture process' {
        foreach ($w in $desktop.FindAll([Windows.Automation.TreeScope]::Children, $pidCondition)) {
            $b = Find-Control $w $byId 'ConfirmRemoval'
            if ($b) { return $b }
        }
    }
    Invoke-Button $confirm
    $refresh = Find-Control $window $byId 'RefreshApps'
    function Read-Result {
        $box = Find-Control $window $byId 'RemovalResults'
        if ($box) { $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value }
    }
    $null = Wait-For 'submitted wizard, still registered' { $refresh.Current.IsEnabled -and (Read-Result) -like '*h*l* kay*tl*' }
    $unreadable = Join-Path $fixture 'unreadable'
    [IO.File]::WriteAllText($unreadable, '')
    Invoke-Button $refresh
    $null = Wait-For 'unreadable inventory, no false success' { $refresh.Current.IsEnabled -and (Read-Result) -like '*okunamad*' }
    [IO.File]::Delete($unreadable)
    [IO.File]::WriteAllText((Join-Path $fixture 'removed'), '')
    $windowPattern = $window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
    $windowPattern.SetWindowVisualState([Windows.Automation.WindowVisualState]::Minimized)
    $windowPattern.SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
    $window.SetFocus()
    $null = Wait-For 'confirmed removal and recovery source in original window' {
        $refresh.Current.IsEnabled -and (Read-Result) -like '*Fixture Editor*Windows kay*tlar*ndan do*ruland*fixture-installer*'
    }
    Invoke-Button $refresh
    $null = Wait-For 'results retained after refresh' {
        $refresh.Current.IsEnabled -and (Read-Result) -like '*do*ruland*fixture-installer*' -and
            !(Find-Control (Find-Control $window $byId 'InstalledApps') $byName 'Fixture Editor')
    }
    Write-Output 'Installed apps window passed: selection, blocked reason, confirmation, pending wizard, unavailable inventory, confirmed removal and retained recovery source.'
} finally {
    if ($process) {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
    $dir = Get-Item -LiteralPath $fixture
    if ($dir.Parent.FullName -ne $tempRoot -or $dir.Name -ne $fixtureName -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Unexpected fixture directory'
    }
    Remove-Item -LiteralPath $dir.FullName -Recurse -Force
}
