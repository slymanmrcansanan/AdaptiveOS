# CHANGELOG.md — AdaptiveOS Değişiklik Günlüğü

## Masaüstü ürün kapsamı · 2026-12-02

- İlk tepsi ve durum penceresi için WPF seçildi. WinUI 3 ile bakım ve kaynak tüketimi karşılaştırması, ölçülmemiş noktalar ve ilk cihaz deneyi [ARCHITECTURE.md](ARCHITECTURE.md) içinde kayıtlıdır.
- Yol haritasında salt okunur masaüstü sürümü, gerçek geri alma ve ölçülebilir faydaya bağlı otomasyon ayrı fazlara alındı. [Yerel HTML kapsam belgesi](PROJE-KAPSAMI.html) kararları kullanıcı açısından özetler.

## Geliştirme düzeni · 2026-12-02

- Masaüstü ürün hedefi, bugünkü CLI ve grafik arayüze geçiş koşulları ayrıntılandırıldı. Çalıştırma ve geliştirme gereksinimleri README'ye işlendi.
- SDK arama sırası `global.json` içinde, iki projenin ortak derleyici ayarları `Directory.Build.props` içinde toplandı. `tools/Test-Project.ps1` Release derlemesini, test programını ve tek canlı örneği sırayla çalıştırır.

## [0.1.0-prototype] — 2026-12-02

- Dokuz başlangıç belgesi gerçek makine, Win32 sözleşmeleri ve upstream kaynaklarla karşılaştırıldı. Zorunlu servis, on bir proje, D3cold tespiti, varsayılan Dengeli plana dönüş ve garantili tasarruf varsayımları düzeltildi.
- Git bu oturumun PATH'inde bulundu. Resmi Windows x64 SDK 10.0.404 SHA-512 kontrolüyle proje içine kuruldu. Başlangıçtaki “Git eksik” kaydı bu oturuma uygulanamaz.
- C# CLI envanter, tek örnek, adaptif izleme, güç bildirimi, plan snapshot'ı ve geri alma önizlemesi sunuyor. Çalışma zamanı yolu standart kullanıcıyla doğrulandı.
- Standart kullanıcı/yönetici WMI karşılaştırması, CPU ve bellek çapraz kontrolü, 26 test ve Release CPU/bellek ölçümleri tamamlandı. Sonuçlar [HARDWARE.md](HARDWARE.md), komutlar [README.md](README.md) içinde.
- Fan/termal metotları ve sistem yazıcıları açık araştırma konularıdır. Dokümantasyon sürümünün tarihsel kayıtları aşağıda korunuyor.

## [0.0.1-docs] — 2026-12-02

### Keşif ve Doğrulama
- Referans cihaz (`Acer Aspire A715-42G`, `AMD Ryzen 5 5500U`, `Radeon Graphics + NVIDIA GTX 1650`, `32 GB RAM`, `Insyde BIOS V1.11`, `Windows 11 Pro Build 26300`) donanım ve yazılım envanteri doğrulandı.
- Windows güvenlik durumu doğrulandı: `VBS` aktif (`VirtualizationBasedSecurityStatus = 2`).
- `root\wmi` altında `AcerGamingFunction` (`ACPI\PNP0C14\APGe_0`, 25 metod), `AcerBiosConfigurationTool`, `MSAcpi_ThermalZoneTemperature`, `KernelThermalPolicyChange` ve `KernelThermalConstraintChange` sınıflarının şemaları çıkarıldı.
- Standart kullanıcı (non-admin) yetkisiyle `AcerGamingFunction`'ın `0x80041003 (Access denied)`, `MSAcpi_ThermalZoneTemperature`'ın `0x8004100c (Not supported)` döndürdüğü gözlemlendi.
- Mevcut geliştirme ortamı tarandı: `PowerShell 5.1`, `winget v1.29.380` ve `.NET 10.0.13 Runtime` mevcut; `Git` ve `.NET 10 SDK` eksik.

### Dokümantasyon
- Kalıcı proje bağlam dosyaları oluşturuldu:
  - `AGENTS.md`, `README.md`, `ARCHITECTURE.md`, `HARDWARE.md`, `RESEARCH.md`, `ROADMAP.md`, `SAFETY.md`, `THIRD_PARTY_LICENSES.md`, `CHANGELOG.md`.
- Gerçekleşebilirlik seviyeleri (Seviye 1–4) ve Aşama 1 uygulama adımları netleştirildi.
