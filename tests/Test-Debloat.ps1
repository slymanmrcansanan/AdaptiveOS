# SPDX-License-Identifier: GPL-3.0-or-later
# Exercise the real selection, journaling and readback code with in-memory AppX registrations.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\src\AdaptiveOS.Agent\Debloat.ps1')
$testPath = Join-Path ([IO.Path]::GetTempPath()) ('AdaptiveOS-AppxTest-' + [Guid]::NewGuid().ToString('N'))
$data = [IO.Directory]::CreateDirectory($testPath).FullName
$receipts = Join-Path $data 'receipts'
$admin = $true
$family = 'Microsoft.GetHelp_8wekyb3d8bbwe'
$other = 'Microsoft.WindowsStore_8wekyb3d8bbwe'
function Registration($familyName,$full,[bool]$bundle) {
    [pscustomobject]@{ Name=$familyName.Split('_')[0]; PackageFamilyName=$familyName; PackageFullName=$full;
        IsBundle=$bundle; NonRemovable=$false; Status='Ok'; SignatureKind='Store'; Dependencies=@() }
}
function Get-AppxPackage($Name,$PackageTypeFilter) {
    $script:packages | Where-Object { !$Name -or $_.Name -eq $Name }
}
function Get-StartApps {
    [pscustomobject]@{Name='Fixture app'; AppID='Example.App_abc!Main'}
}
function New-TestProgram($label, $caption) {
    $verb = [pscustomobject]@{ Name=$caption }
    $verb | Add-Member ScriptMethod DoIt {
        $script:launches++
        $receipt = Get-Content -Encoding UTF8 -Raw -LiteralPath (Join-Path $receipts ($desktopId + '.json')) | ConvertFrom-Json
        if ($receipt.State -ne 'pending' -or $receipt.Source -ne 'fixture installer' -or $receipt.Checkpoint -ne 42) {
            throw 'Desktop dispatch preceded its recovery record'
        }
        if ($script:wizardCompletes) { $script:programs = @() }
    }
    $program = [pscustomobject]@{ Name=$label; Action=$verb; Version='1.2' }
    $program | Add-Member ScriptMethod Verbs { @($this.Action) }
    $program | Add-Member ScriptMethod ExtendedProperty {
        param($property)
        switch ($property) {
            'System.Software.ProductVersion' { $this.Version }
            'System.Software.Publisher' { 'Example' }
            'System.Software.SupportUrl' { '<a id="launchsupporturl">https://example.test/</a>' }
        }
    }
    $program
}
function Get-ProgramsFolder {
    if ($script:desktopUnavailable) { throw 'fixture desktop unavailable' }
    $folder = [pscustomobject]@{}
    $folder | Add-Member ScriptMethod Items { $script:programs }
    $folder
}
function New-RemovalCheckpoint {
    if (!$script:checkpointAvailable) { throw 'fixture checkpoint unavailable' }
    42
}
function Remove-AppxPackage($Package,$Confirm) {
    if ($Package -ne 'fixture-bundle') { throw 'Unexpected removal target' }
    $before = Get-Content -LiteralPath (Join-Path $receipts ($family + '.json')) -Raw | ConvertFrom-Json
    if ($before.State -ne 'pending' -or $before.Original -ne $Package -or !$before.Store) { throw 'Missing durable receipt' }
    if ($script:deploymentFails) {throw 'fixture deployment error'}
    $script:packages = @($script:packages | Where-Object PackageFamilyName -ne $family)
}
function Assert-That([bool]$condition,$message) { if (!$condition) { throw $message } }
try {
    $script:packages = @((Registration $family 'fixture-bundle' $true),(Registration $family 'fixture-main' $false),
        (Registration $other 'store-main' $false))
    $script:checkpointAvailable = $true
    $script:programs = @((New-TestProgram 'Fixture app' '&Uninstall/Change'))
    $request = @{ Items=@(@{ Family=$family; FullName='fixture-bundle' }); AllowNoCheckpoint=$false }
    $script:packages += (Registration 'Example.App_abc' 'example-main' $false)
    $audit = Get-InstalledApps
    Assert-That ($audit.Items.Count -eq 4 -and !$audit.Unavailable.Count) 'Audit lost a source or duplicated a package bundle'
    Assert-That (@($audit.Items | Where-Object Label -eq 'Fixture app').Count -eq 2) 'Distinct programs with the same label were merged'
    $unknown = $audit.Items | Where-Object Family -eq 'Example.App_abc'
    Assert-That ($unknown.Kind -eq 'Appx' -and $unknown.State -eq 'windows' -and $unknown.AppId -eq 'Example.App_abc!Main' -and !$unknown.Eligible -and $unknown.Reason -eq 'not-in-catalog') 'Uncatalogued app lost its shell identity or removal reason'
    Assert-That (($audit.Items | Where-Object Family -eq $other).Kind -eq 'Component') 'Non-launchable package missing from component view'
    $script:desktopUnavailable = $true
    $partial = Get-InstalledApps
    Assert-That ($partial.Items.Count -eq 3 -and $partial.Unavailable -contains 'Desktop') 'Desktop failure masked package inventory'
    $script:desktopUnavailable = $false
    $rejected = $false
    try { Invoke-ApprovedRemoval @{ Items=@(@{ Family='Example.App_abc'; FullName='example-main' }) } | Out-Null }
    catch { $rejected = $_.Exception.Message -eq 'Invalid package selection.' }
    Assert-That $rejected 'Broader inventory bypassed removal checks'
    $row = @(Get-Inventory)
    Assert-That ($row.Count -eq 1 -and $row[0].Eligible -and $row[0].FullName -eq 'fixture-bundle') 'Unexpected inventory'
    $script:packages[2].Dependencies = @($script:packages[1])
    $dependent = Get-Inventory
    Assert-That (!$dependent.Eligible -and $dependent.Reason -eq 'dependency') 'Dependent package lost its removal reason'
    $script:packages[2].Dependencies = @()
    $script:packages[1].NonRemovable = $true
    $protected = Get-Inventory
    Assert-That (!$protected.Eligible -and $protected.Reason -eq 'non-removable') 'Protected package lost its Windows removal reason'
    $script:packages[1].NonRemovable = $false
    $request.Items[0].FullName = 'old-version'
    Assert-That (!(Invoke-ApprovedRemoval $request).Results[0].Removed) 'Stale selection accepted'
    $request.Items[0].FullName = 'fixture-bundle'
    $script:checkpointAvailable = $false
    Assert-That ((Invoke-ApprovedRemoval $request).Status -eq 'checkpoint-unavailable') 'Checkpoint failure ignored'
    $script:checkpointAvailable = $true
    $script:deploymentFails = $true
    Assert-That (!(Invoke-ApprovedRemoval $request).Results[0].Removed) 'Failed deployment reported success'
    $script:deploymentFails = $false
    Assert-That ((Invoke-ApprovedRemoval $request).Results[0].Removed) 'Removal not verified'
    Assert-That ((Get-Inventory).State -eq 'absent') 'Interrupted or removed app has no recovery row'
    Assert-That ((Invoke-ApprovedRemoval $request).Results[0].Error -eq 'already-absent') 'Duplicate removal was not handled'
    $script:packages += (Registration $family 'reinstalled-main' $false)
    Assert-That ((Get-Inventory).State -eq 'installed') 'Reinstallation not detected'
    Assert-That (@($script:packages | Where-Object PackageFamilyName -eq $other).Count -eq 1) 'Store changed'
    $desktop = Get-DesktopInventory
    $desktopId = $desktop.Family
    Assert-That ($desktop.Eligible -and $desktop.Recovery -eq 'https://example.test/') 'Missing native remove verb or recovery site'
    $desktopItem = @{ Kind='Desktop'; Family=$desktopId; FullName=$desktop.FullName; Source='fixture installer' }
    $both = @{Items=@($desktopItem, $request.Items[0]); AllowNoCheckpoint=$false}
    $script:launches = 0
    $script:programs += (New-TestProgram 'Fixture app' '&Uninstall/Change')
    Assert-That (@(Get-DesktopInventory | Where-Object { $_.Eligible -or $_.Reason -ne 'ambiguous' }).Count -eq 0) 'Ambiguous desktop identities lost their reason'
    $null = Invoke-ApprovedRemoval $both
    $script:programs = @((New-TestProgram 'Fixture app' '&Modify'))
    $modify = Get-DesktopInventory
    Assert-That (!$modify.Eligible -and $modify.Reason -eq 'modify-only') 'Modify-only program lost its removal reason'
    $null = Invoke-ApprovedRemoval $both
    $script:programs = @((New-TestProgram 'Riot Vanguard' '&Uninstall'))
    $guarded = Get-DesktopInventory
    Assert-That (!$guarded.Eligible -and $guarded.Reason -eq 'protected') 'Protected desktop program lost its removal reason'
    $null = Invoke-ApprovedRemoval $both
    $script:programs = @((New-TestProgram 'Fixture app' '&Uninstall/Change'))
    $script:programs[0].Version = '2.0'
    $null = Invoke-ApprovedRemoval $both
    Assert-That ($script:launches -eq 0) 'Changed or protected desktop selection launched'
    $script:programs[0].Version = '1.2'
    $opening = Invoke-ApprovedRemoval $both
    Assert-That ($opening.Results[0].State -eq 'submitted' -and !$opening.Results[0].Removed -and
        $opening.Results[1].State -eq 'deferred' -and $script:launches -eq 1) 'Open wizard reported success or started another removal'
    $null = Invoke-ApprovedRemoval $both
    Assert-That ($script:launches -eq 1) 'Stale desktop retry launched twice'
    $script:programs = @()
    $deskFile = Join-Path $receipts ($desktopId + '.json')
    $script:desktopUnavailable = $true
    $null = Get-InstalledApps -ReconcileDesktop
    Assert-That ((Get-Content -Raw $deskFile | ConvertFrom-Json).State -eq 'submitted') 'Missing inventory confirmed removal'
    $script:desktopUnavailable = $false
    $null = Get-InstalledApps -ReconcileDesktop
    Assert-That ((Get-Content -Raw $deskFile | ConvertFrom-Json).State -eq 'removed') 'Refresh did not reconcile a completed wizard'
    $script:programs = @((New-TestProgram 'Fixture app' '&Uninstall/Change'))
    $desktopItem.Previous = (Get-DesktopInventory).Previous
    $script:wizardCompletes = $true
    $finished = Invoke-ApprovedRemoval @{Items=@($desktopItem); AllowNoCheckpoint=$false}
    Assert-That ($finished.Results[0].Removed -and !(Get-DesktopInventory) -and $script:launches -eq 2) 'Desktop removal not verified'
    $script:programs = @((New-TestProgram 'Fixture app' '&Uninstall/Change'))
    Assert-That ((Get-DesktopInventory).Eligible) 'Reinstalled desktop fixture is missing'
    Write-Output 'Desktop fixture passed: native verb, recovery source, identity drift, ambiguous selection, protected item, pending wizard, serial dispatch, retry, readback and reinstall.'
    Write-Output 'AppX fixture passed: inventory, dependency, protected package, version drift, checkpoint, receipt, failed deployment, retry, removal and reinstall.'
} finally {
    # Only the known receipt and lock created by this test may be removed.
    foreach ($name in @(($family + '.json'),($desktopId + '.json'),'apply.lock')) {
        $path = Join-Path $receipts $name
        if ([IO.File]::Exists($path)) { [IO.File]::Delete($path) }
    }
    if ([IO.Directory]::Exists($receipts)) { [IO.Directory]::Delete($receipts) }
    [IO.Directory]::Delete($data)
}
