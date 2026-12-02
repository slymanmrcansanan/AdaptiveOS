# SPDX-License-Identifier: GPL-3.0-or-later

[windows]
set shell := ["cmd.exe", "/C"]

# Kullanılabilir komutları göster.
default:
    @just --list

# Release derlemesini ve Core testlerini çalıştır.
[unix]
test:
    dotnet build AdaptiveOS.sln -c Release -m:1
    dotnet run --project tests/AdaptiveOS.Core.Tests -c Release --no-build

# Release derlemesini, Core ve Windows testlerini ve canlı örneği çalıştır.
[windows]
test:
    powershell.exe -NoProfile -File tools\Test-Project.ps1
