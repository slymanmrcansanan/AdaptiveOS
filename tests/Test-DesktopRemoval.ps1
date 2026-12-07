# SPDX-License-Identifier: GPL-3.0-or-later
# Interactive Acer check. Register a temporary per-user program whose only uninstall
# action deletes its own unique registration, then inspect the actual Explorer dispatch.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\src\AdaptiveOS.Agent\Debloat.ps1')
if ($admin) { throw 'Run the desktop fixture as the standard interactive user.' }
$suffix = [Guid]::NewGuid().ToString('N')
$label = 'Shell removal fixture ' + $suffix
$subkey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\AdaptiveOSFixture-' + $suffix
$userHive = [Microsoft.Win32.Registry]::CurrentUser
$receipts = Join-Path ([IO.Path]::GetTempPath()) ('AdaptiveOS-ShellReceipt-' + $suffix)
$regExe = Join-Path ([Environment]::SystemDirectory) 'reg.exe'
$row = $null
function Install-Fixture {
    $key = $userHive.CreateSubKey($subkey)
    try {
        $key.SetValue('DisplayName',$label)
        $key.SetValue('Publisher','AdaptiveOS fixture')
        $key.SetValue('DisplayVersion','1.0')
        $key.SetValue('UninstallString',('"{0}" delete "HKCU\{1}" /f' -f $regExe,$subkey))
    } finally { $key.Dispose() }
}
try {
    [IO.Directory]::CreateDirectory($receipts) | Out-Null
    Install-Fixture
    $row = @(Get-DesktopInventory | Where-Object Label -ceq $label)
    if ($row.Count -ne 1 -or !$row[0].Eligible) { throw 'Test registration absent or ambiguous.' }
    $item = @{Family=$row[0].Family; FullName=$row[0].FullName; Source='Test-DesktopRemoval.ps1'}
    $result = Invoke-DesktopRemoval $item $null
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    do {
        $key = $userHive.OpenSubKey($subkey)
        if ($null -eq $key) { break }
        $key.Dispose()
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $deadline)
    if ($null -ne $key -or @(Get-DesktopInventory -Family $item.Family).Count) { throw 'Test registration was not removed.' }
    $receipt = Get-Content -Encoding UTF8 -Raw -LiteralPath (Join-Path $receipts ($item.Family + '.json')) | ConvertFrom-Json
    if ($receipt.Source -ne $item.Source -or $receipt.State -notin 'submitted','removed') { throw 'Missing dispatch receipt.' }
    Install-Fixture
    if (@(Get-DesktopInventory -Family $item.Family).Count -ne 1) { throw 'Reinstalled test registration missing.' }
    Write-Output "Desktop shell fixture passed: registered, dispatched ($($result.State)), absent in registry and Explorer, reinstalled and read back."
} finally {
    $userHive.DeleteSubKey($subkey,$false)
    if ($row.Count -eq 1) { [IO.File]::Delete((Join-Path $receipts ($row[0].Family + '.json'))) }
    if ([IO.Directory]::Exists($receipts)) { [IO.Directory]::Delete($receipts) }
}
