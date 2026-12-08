# SPDX-License-Identifier: GPL-3.0-or-later
# Windows PowerShell 5.1. Apply dispatches removals. Refresh can reconcile their receipts.
[CmdletBinding()]
param([ValidateSet('Audit','Refresh','Apply')][string]$Action = 'Audit')
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$env:PSModulePath = Join-Path $PSHOME 'Modules'
Import-Module (Join-Path $PSHOME 'Modules\Appx\Appx.psd1')
$catalog = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'DebloatCatalog.psd1')
$me = [Security.Principal.WindowsIdentity]::GetCurrent()
$admin = [Security.Principal.WindowsPrincipal]::new($me).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$data = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'AdaptiveOS\data'
$receipts = Join-Path $data ('appx-' + $me.User.Value)

function Get-Inventory([hashtable]$AppNames = @{}, [switch]$AllPackages) {
    $packages = @(Get-AppxPackage -PackageTypeFilter Main,Bundle,Framework,Optional)
    # Expand dependency metadata once. Ignore self references between bundle and main package.
    $required = @{}
    foreach ($p in $packages) {
        foreach ($d in $p.Dependencies) {
            if ($d.PackageFamilyName -and $d.PackageFamilyName -ne $p.PackageFamilyName) {
                $required[$d.PackageFamilyName] = $true
            }
        }
    }
    $groups = @{}
    foreach ($p in $packages) { $groups[$p.PackageFamilyName] += @($p) }
    $families = if ($AllPackages) { @($groups.Keys) + @($catalog.Keys) | Sort-Object -Unique } else { $catalog.Keys }
    foreach ($family in $families) {
        $matches = $groups[$family]
        $entry = $catalog[$family]
        if (!$matches.Count -and !($admin -and (Test-Path -LiteralPath (Join-Path $receipts ($family + '.json'))))) { continue }
        $bundles = @($matches | Where-Object IsBundle)
        $targets = if ($bundles.Count) { $bundles } else { $matches }
        $target = @($targets) | Select-Object -First 1
        $protected = @($matches | Where-Object { $_.NonRemovable -or $_.IsFramework -or $_.IsResourcePackage -or
            $_.IsDevelopmentMode -or $_.IsOptional -or $_.IsPartiallyStaged -or [string]$_.Status -ne 'Ok' -or [string]$_.SignatureKind -ne 'Store' })
        $reason = if (!$matches.Count) { 'absent' }
            elseif ($required.ContainsKey($family)) { 'dependency' }
            elseif ($protected.Count) {
                $blocked = $protected[0]
                if ($blocked.NonRemovable) { 'non-removable' }
                elseif ($blocked.IsFramework -or $blocked.IsResourcePackage -or $blocked.IsOptional) { 'support-package' }
                elseif ($blocked.IsDevelopmentMode -or [string]$blocked.SignatureKind -ne 'Store') { 'not-store-release' }
                else { 'package-not-ready' }
            }
            elseif (@($targets).Count -ne 1) { 'ambiguous' }
            elseif (!$entry) { 'not-in-catalog' }
        $eligible = !$reason
        $state = if (!$matches.Count) {'absent'} elseif (!$eligible) {'protected'} else {'installed'}
        $kind = 'Appx'
        $startApp = $AppNames[$family]
        $label = $startApp.Name
        $product = $null
        $impact = $null
        if ($entry) {
            $label, $product, $impact = $entry
        } elseif (!$label -or $target.NonRemovable -or $required.ContainsKey($family) -or $target.IsFramework) {
            $kind = 'Component'
            $state = 'component'
        } else {
            $state = 'windows'
        }
        if (!$label) { $label = $target.Name }
        [pscustomobject]@{ Family=$family; FullName=$target.PackageFullName; Label=$label; Product=$product;
            Impact=$impact; State=$state; Eligible=$eligible; Reason=$reason; Kind=$kind; Version=[string]$target.Version; AppId=$startApp.AppID }
    }
}

function Get-ProgramsFolder {
    # Obtain the automation object hosted by the interactive desktop. Vendor uninstallers
    # start via Explorer, never by evaluating a registration's command in the elevated agent.
    $shell = New-Object -ComObject Shell.Application
    $location = 0
    $unused = $null
    $window = 0
    $desktop = $shell.Windows().FindWindowSW([ref]$location,[ref]$unused,8,[ref]$window,1)
    $interactive = $desktop.Document.Application
    if (!$interactive -or $interactive.Namespace(40).Self.Path -ne [Environment]::GetFolderPath('UserProfile')) {
        throw 'The current account must own the interactive desktop.'
    }
    $folder = $interactive.Namespace('shell:ChangeRemoveProgramsFolder')
    if (!$folder) { throw 'Programs and Features is unavailable.' }
    return $folder
}

function Get-DesktopKey([string[]]$parts) {
    $hash = [Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $parts -Compress))
        return [BitConverter]::ToString($hash.ComputeHash($bytes)).Replace('-','')
    } finally { $hash.Dispose() }
}

function Get-DesktopInventory([string]$Family, [switch]$WithVerb) {
    $folder = Get-ProgramsFolder
    $rows = @{}
    foreach ($item in $folder.Items()) {
        if (!$item.Name) { continue }
        $name = [string]$item.Name
        $publisher = [string]$item.ExtendedProperty('System.Software.Publisher')
        $directory = [string]$item.ExtendedProperty('System.Software.InstallLocation')
        $id = 'desktop-' + (Get-DesktopKey @($name,$publisher,$directory))
        if ($Family -and $Family -cne $id) { continue }
        $version = [string]$item.ExtendedProperty('System.Software.ProductVersion')
        $verb = $null
        $canModify = $false
        foreach ($candidate in $item.Verbs()) {
            $caption = $candidate.Name.Replace('&','').Trim()
            if ($caption -in 'Değiştir','Change','Modify') { $canModify = $true }
            if ($caption -in 'Kaldır','Uninstall','Kaldır/Değiştir','Uninstall/Change') {
                $verb = $candidate
                break
            }
        }
        $protected = $name -match '^(AdaptiveOS|Riot Vanguard|Riot Client|Easy[ -]?Anti[ -]?Cheat|BattlEye|EA (AntiCheat|Javelin|app)|FACEIT|ESEA|nProtect GameGuard|XIGNCODE3|Ricochet Anti-Cheat|Gaming Services|Epic Games Launcher|Epic Online Services|Steam$|Microsoft (Defender|Update Health Tools)|Windows (Defender|Update))'
        $state = if ($protected) { 'protected' } elseif ($verb) { 'installed' } else { 'no-uninstall' }
        $url = [Net.WebUtility]::HtmlDecode(([string]$item.ExtendedProperty('System.Software.SupportUrl') -replace '<[^>]+>','')).Trim()
        if ($url -notmatch '^https?://') { $url = '' }
        $row = [pscustomobject]@{ Kind='Desktop'; Family=$id; FullName=(Get-DesktopKey @($id,$version,[string]$verb.Name));
            Label=$name; Publisher=$publisher; Version=$version; State=$state; Eligible=($state -eq 'installed');
            Reason=$(if ($state -eq 'no-uninstall' -and $canModify) { 'modify-only' } else { $state }); Recovery=$url; Previous=$null }
        if ($admin) {
            $file = Join-Path $receipts ($id + '.json')
            if ([IO.File]::Exists($file)) {
                try {
                    $prior = Get-Content -Encoding UTF8 -Raw -LiteralPath $file | ConvertFrom-Json
                    if (!$prior.Attempt -or $prior.Family -cne $id -or $prior.User -ne $me.User.Value) { throw 'Invalid receipt' }
                    $row.Previous = $prior.Attempt
                    if (!$row.Recovery) { $row.Recovery = $prior.Source }
                } catch { $row.Eligible = $false; $row.State = $row.Reason = 'receipt-error' }
            }
        }
        if ($WithVerb) { $row | Add-Member NoteProperty Verb $verb }
        if ($rows.ContainsKey($id)) {
            # Identical visible registrations cannot be safely selected independently.
            $row.Eligible = $false
            $row.State = $row.Reason = 'ambiguous'
            $rows[$id].Eligible = $false
            $rows[$id].State = $rows[$id].Reason = 'ambiguous'
            $row
        } else { $rows[$id] = $row }
    }
    $rows.Values
}

function Get-InstalledApps([switch]$ReconcileDesktop) {
    $names = @{}
    $errors = @()
    try {
        foreach ($app in Get-StartApps) {
            $family, $id = $app.AppID -split '!',2
            if ($id -and !$names.ContainsKey($family)) { $names[$family] = $app }
        }
    } catch { $errors += 'StartApps' }
    $items = @()
    try { $items += @(Get-Inventory -AppNames $names -AllPackages) } catch { $errors += 'Appx' }
    $lock = $null
    if ($ReconcileDesktop -and $admin -and [IO.Directory]::Exists($receipts)) {
        try { $lock = [IO.File]::Open((Join-Path $receipts 'apply.lock'),'OpenOrCreate','ReadWrite','None') }
        catch [IO.IOException] { } # Another removal owns the journal. An audit can still read it.
    }
    try {
        $desktop = @(Get-DesktopInventory)
        $items += $desktop
        if ($lock) {
            foreach ($file in [IO.Directory]::EnumerateFiles($receipts,'desktop-*.json')) {
                $id = [IO.Path]::GetFileNameWithoutExtension($file)
                if ($id -cnotmatch '^desktop-[A-F0-9]{64}$' -or $id -in $desktop.Family) { continue }
                try {
                    $saved = Get-Content -Encoding UTF8 -Raw -LiteralPath $file | ConvertFrom-Json
                    if ($saved.Family -ceq $id -and $saved.User -eq $me.User.Value -and $saved.State -in 'pending','submitted') {
                        $saved.State = 'removed'
                        $saved | Add-Member NoteProperty VerifiedUtc ([DateTime]::UtcNow.ToString('o')) -Force
                        Write-Receipt $id $saved
                    }
                } catch { if ('Receipt' -notin $errors) { $errors += 'Receipt' } }
            }
        }
    } catch { $errors += 'Desktop' }
    finally { if ($lock) { $lock.Dispose() } }
    @{ Administrator=$admin; Items=@($items | Sort-Object Label,Kind,Version); Unavailable=$errors }
}

function Write-Receipt($family, $record) {
    $file = Join-Path $receipts ($family + '.json')
    $tmp = Join-Path $receipts ([Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes(($record | ConvertTo-Json -Compress))
        $stream = [IO.File]::Open($tmp, 'CreateNew', 'Write', 'None')
        try { $stream.Write($bytes,0,$bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
        if ([IO.File]::Exists($file)) { [IO.File]::Replace($tmp,$file,[System.Management.Automation.Language.NullString]::Value) } else { [IO.File]::Move($tmp,$file) }
    } finally { if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) } }
}

function Save-Receipt($row, $state, $checkpoint) {
    Write-Receipt $row.Family ([ordered]@{ User=$me.User.Value; Family=$row.Family; Original=$row.FullName; State=$state;
        Store=('ms-windows-store://pdp/?ProductId=' + $row.Product); Checkpoint=$checkpoint; Utc=[DateTime]::UtcNow.ToString('o') })
}

function Invoke-DesktopRemoval($item, $checkpoint) {
    $found = @(Get-DesktopInventory -Family $item.Family -WithVerb)
    if (!$found.Count) { throw 'Program kaydı artık yok.' }
    $row = $found[0]
    if ($found.Count -ne 1 -or !$row.Eligible -or !$row.Verb -or $row.FullName -cne $item.FullName) {
        throw 'Program veya kaldırma işlemi değişti. Listeyi yenileyin.'
    }
    if ([string]$row.Previous -cne [string]$item.Previous) { throw 'Başka bir kaldırma isteği kaydedildi. Listeyi yenileyin.' }
    $record = [ordered]@{ User=$me.User.Value; Family=$row.Family; Original=$row.FullName; Label=$row.Label;
        Publisher=$row.Publisher; Version=$row.Version; Source=$item.Source; Checkpoint=$checkpoint;
        Attempt=[Guid]::NewGuid().ToString('N'); State='pending'; Utc=[DateTime]::UtcNow.ToString('o') }
    Write-Receipt $row.Family $record
    $row.Verb.DoIt() | Out-Null
    $record.State = 'submitted'
    Write-Receipt $row.Family $record
    $remaining = @(Get-DesktopInventory -Family $row.Family)
    if (!$remaining.Count) {
        $record.State = 'removed'
        Write-Receipt $row.Family $record
    }
    [pscustomobject]@{ Family=$row.Family; Removed=(!$remaining.Count); State=$record.State; Error='' }
}

function New-RemovalCheckpoint {
    $tag = 'AdaptiveOS Uninstall ' + [Guid]::NewGuid().ToString('N')
    Checkpoint-Computer -Description $tag -RestorePointType APPLICATION_UNINSTALL -WarningAction Stop
    $point = Get-ComputerRestorePoint | Where-Object Description -eq $tag | Select-Object -First 1
    if (!$point) { throw 'Windows did not confirm the restore point.' }
    return $point.SequenceNumber
}

function Invoke-ApprovedRemoval($request) {
    if (!$admin) { throw 'Open the AdaptiveOS debloat window as administrator.' }
    if (!(Test-Path -LiteralPath $data -PathType Container)) { throw 'The installed AdaptiveOS data directory is required.' }
    $selection = @($request.Items)
    if (!$selection.Count) { throw 'Invalid selection.' }
    $seen = @{}
    foreach ($item in $selection) {
        if (!$item.Family -or !$item.FullName -or $seen.ContainsKey($item.Family)) { throw 'Invalid package selection.' }
        if ($item.Kind -eq 'Desktop') {
            if ($item.Family -cnotmatch '^desktop-[A-F0-9]{64}$' -or $item.Source -isnot [string] -or
                [string]::IsNullOrWhiteSpace($item.Source) -or $item.Source.Length -gt 1024) { throw 'Invalid desktop selection or recovery source.' }
        } elseif (!$catalog.ContainsKey($item.Family)) { throw 'Invalid package selection.' }
        $seen[$item.Family] = $true
    }
    [IO.Directory]::CreateDirectory($receipts) | Out-Null
    $lock = [IO.File]::Open((Join-Path $receipts 'apply.lock'),'OpenOrCreate','ReadWrite','None')
    try {
        $checkpoint = $null
        try { $checkpoint = New-RemovalCheckpoint }
        catch {
            if ($request.AllowNoCheckpoint -isnot [bool] -or !$request.AllowNoCheckpoint) {
                return @{ Status='checkpoint-unavailable'; Message=$_.Exception.Message; Results=@() }
            }
        }
        $waitingForWizard = $false
        $results = foreach ($item in $selection) {
            if ($waitingForWizard) {
                [pscustomobject]@{ Family=$item.Family; Removed=$false; State='deferred'; Error='' }
                continue
            }
            try {
                if ($item.Kind -eq 'Desktop') {
                    $result = Invoke-DesktopRemoval $item $checkpoint
                    $waitingForWizard = $result.State -eq 'submitted'
                    $result
                    continue
                }
                $row = Get-Inventory | Where-Object Family -eq $item.Family
                if (!$row -or $row.State -eq 'absent') { throw 'already-absent' }
                if (!$row.Eligible -or $row.FullName -cne $item.FullName) { throw 'changed-or-protected' }
                Save-Receipt $row 'pending' $checkpoint
                $deploymentError = $null
                try { Remove-AppxPackage -Package $row.FullName -Confirm:$false } catch { $deploymentError = $_.Exception.Message }
                $remaining = @(Get-AppxPackage -Name ($row.Family.Split('_')[0]) -PackageTypeFilter Main,Bundle |
                    Where-Object PackageFamilyName -eq $row.Family)
                if ($remaining.Count) {
                    Save-Receipt $row 'still-registered' $checkpoint
                    if ($deploymentError) { throw $deploymentError }
                    throw 'still-installed'
                }
                Save-Receipt $row 'removed' $checkpoint
                [pscustomobject]@{ Family=$item.Family; Removed=$true; Error='' }
            } catch {
                if ($item.Kind -eq 'Desktop') { $waitingForWizard = $true }
                [pscustomobject]@{ Family=$item.Family; Removed=$false; Error=$_.Exception.Message }
            }
        }
        return @{ Status='complete'; Results=@($results); Checkpoint=$checkpoint }
    } finally { $lock.Dispose() }
}

if ($MyInvocation.InvocationName -eq '.') { return }
if ($Action -ne 'Apply') {
    $answer = Get-InstalledApps -ReconcileDesktop:($Action -eq 'Refresh')
} else {
    $request = [Console]::In.ReadToEnd() | ConvertFrom-Json
    $answer = Invoke-ApprovedRemoval $request
}
ConvertTo-Json -InputObject $answer -Depth 5 -Compress
