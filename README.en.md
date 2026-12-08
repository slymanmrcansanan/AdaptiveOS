<!-- SPDX-License-Identifier: GPL-3.0-or-later -->
# AdaptiveOS

AdaptiveOS is an open-source Windows 11 desktop tool for inspecting process activity and managing selected applications. The tray shows recent CPU and I/O activity, which can help identify a busy process after a fan spike. Double-click the tray icon to open installed apps. Select a row to see its removal options. Results stay in the same window. AdaptiveOS can launch a desktop program's registered uninstaller or remove supported Store packages from the current account. The interface and detailed guides are in Turkish. [Türkçe README](README.md)

## Try the CLI

Build from source on Windows x64 with Git and a stable .NET 10 x64 SDK compatible with the repository's 10.0.400 feature-band baseline. Open ordinary PowerShell and run the following commands. [SDK settings](global.json) · [Microsoft downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

```powershell
git clone https://github.com/slymanmrcansanan/AdaptiveOS.git
cd AdaptiveOS
dotnet --version
dotnet build AdaptiveOS.sln -c Release
$cli = '.\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
& $cli sample
```

The last command prints a JSON record with a UTC timestamp, CPU usage, available memory and power status. It runs without installing the service. Use `& $cli --help` for the commands available in your revision. Windows developers can run the standard test suite with `.\tools\Test-Project.ps1`.

## Install and recover

For the tray, the machine-wide x64 .NET 10 runtimes must include both `Microsoft.NETCore.App` and `Microsoft.WindowsDesktop.App`. From a trusted source copy, open elevated 64-bit Windows PowerShell as the signed-in desktop user, change to the repository root and run `.\tools\Install-AdaptiveOS.ps1`. It publishes to `%ProgramFiles%\AdaptiveOS`, starts the `AdaptiveOS` LocalSystem service and registers the elevated `AdaptiveOS Agent` logon task for that account. `Get-Service AdaptiveOS` should report `Running`. The `-ServiceOnly` option installs just the service.

To undo active service settings, use `Ctrl+Alt+Shift+R` from the tray session or run `restore-all` with the elevated CLI. Application removals have a separate recovery path through the recorded installer or Store listing. Save any reinstall information you need before removing AdaptiveOS with `.\tools\Uninstall-AdaptiveOS.ps1` from elevated PowerShell. A successful uninstall deletes the installation directory and its records. [Usage and troubleshooting](docs/KULLANIM.md)

## Project status and participation

Hardware observations come from an Acer Aspire A715-42G. Fan control, automatic power profiles and dGPU sleep management are planned features. Device-specific results, including limitations, are recorded with their test conditions. [Measurements](HARDWARE.md) · [Roadmap](ROADMAP.md)

For a bug report, include the commit, Windows build, privilege level, action and observed result. Remove personal details from log excerpts. For a suspected vulnerability, use the repository's private reporting option when available. If it is unavailable, request a private contact channel in an issue and reserve the details for that channel. [Contributing](CONTRIBUTING.md) · [Security policy](SECURITY.md)

AdaptiveOS is licensed under GPL-3.0-or-later. [License text](LICENSE) · [Third-party notices](THIRD_PARTY_LICENSES.md)
