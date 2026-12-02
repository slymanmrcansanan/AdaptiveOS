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

# Acer doğrulamasını çalıştır ve çıktıyı artifacts/acer-test.txt dosyasına yaz.
[windows]
test:
    @if not exist artifacts mkdir artifacts
    @echo Acer dogrulamasi calisiyor. Cikti artifacts\acer-test.txt dosyasina yaziliyor.
    @powershell.exe -NoProfile -File tools\Test-Project.ps1 -WithMeasurements > artifacts\acer-test.txt 2>&1 || (type artifacts\acer-test.txt & exit /b 1)
    @type artifacts\acer-test.txt

# Standart Acer kontrolleri ve yönetici gerektiren servis yaşam döngüsü.
[windows]
test-acer:
    @if not exist artifacts mkdir artifacts
    @echo Acer servis dogrulamasi calisiyor. Cikti artifacts\acer-test.txt dosyasina yaziliyor.
    @powershell.exe -NoProfile -File tools\Test-Project.ps1 -WithMeasurements -WithService > artifacts\acer-test.txt 2>&1 || (type artifacts\acer-test.txt & exit /b 1)
    @type artifacts\acer-test.txt
