# AGENTS.md — AdaptiveOS Geliştirme ve Oturum Rehberi

Bu dosya, **AdaptiveOS** projesi üzerinde çalışan tüm AI ajanları ve geliştiriciler için çalışma rehberidir. Teknik iddialar kaynak, ölçüm ve güncel cihaz gözlemleriyle sınanır. Yeni bir oturum başladığında önce bu dosyayı, ardından `ARCHITECTURE.md`, `HARDWARE.md`, `SAFETY.md` ve `ROADMAP.md` dosyalarını okuyarak kalınan yerden devam edilmelidir.

---

## 1. Proje Vizyonu ve Hedef

**AdaptiveOS**, Windows 11 üzerinde çalışan, bilgisayarın mevcut iş yükünü anlayan ve kaynaklarını otomatik olarak yöneten bütünleşik, adaptif bir sistem yönetim katmanıdır. Başka bir Görev Yöneticisi, telemetri aracı veya debloat betiği değildir. Telemetri karar motorunun girdisidir.

Proje kişisel kullanım içindir. Yönetici, LocalSystem servisi ve imzalı çekirdek sürücüsü kullanılabilir. Sınırları [SAFETY.md](SAFETY.md) belirler.

### Ana yetenekler
- **Dinamik süreç yönetimi:** öncelik, G/Ç ve bellek önceliği, EcoQoS, CPU Sets, affinity, ön plana göre kaynak dağıtımı, senaryo bitince geri yükleme.
- **Güç ve donanım:** AdaptiveOS'a ait güç şemaları, boost/EPP/en yüksek işlemci durumu, AMD SMU limitleri (PawnIO), GPU seçimi, AC/DC ayrımı.
- **Termal yönetim:** sıcaklık, güç ve gürültü dengesi. Fan kontrolü yalnız cihazda doğrulanırsa.
- **Deep debloat:** AppX, servis, görev, başlangıç ve isteğe bağlı bileşenlerin kullanım kanıtına dayalı denetimi, profilleri ve geri alınması.
- **Adaptif karar motoru:** Ölç → Sınıflandır → Karar ver → Uygula → Sonucu ölç → Gerekirse geri al. Histerezis, bekleme süreleri, durum makinesi. Deterministik ve açıklanabilir.
- **Masaüstü deneyimi:** başlangıç uygulamaları, Explorer ve animasyon ayarları, pencere ve sanal masaüstü yönetimi, AutoHotkey ile uyum.

### Temel Hedefler
- Düşük enerji tüketimi ve boşta minimum arka plan yükü.
- Sessiz çalışma (özellikle boşta gereksiz fan devri yükselmesinin önlenmesi).
- macOS benzeri akıcı, takılmasız masaüstü deneyimi (foreground önceliklendirme, arka plan CPU/I/O kısma).
- Harici GPU (dGPU) uykusunun (D3cold) gereksiz sensör yoklamalarıyla bozulmaması.
- Tüm mevcut sistem araçlarını ayrı ayrı kurmak yerine, doğrulanmış açık kaynak mimarilerden ilham alan **tek, temiz, bütünleşik** bir yerli Windows uygulaması geliştirmek.

---

## 2. Referans donanım

Referans cihaz Acer Aspire A715-42G'dir. Envanter, BIOS ve sürücü sürümleri, güç planı ve yetkiye göre ölçülen WMI sonuçları [HARDWARE.md](HARDWARE.md) içinde tarihlidir. Bir sonraki oturumda yeni ölçümü oraya kaydet.

---

## 3. Zorunlu Çalışma ve Güvenlik Kuralları

1. **Doğrulanmamış Donanım Varsayımı Yapma:** Bir WMI sınıfının veya metodunun şemada görünmesi, o metodun bu BIOS/EC üzerinde çalıştığını kanıtlamaz. Çalıştığı gerçek cihazda test edilmeden "destekleniyor" yazma.
2. **Belgelenmemiş Adreslere/Metodlara Rastgele Yazma:**
   - Belgelenmemiş EC (Embedded Controller) adreslerine yazma.
   - `SetGamingFanBehavior`, `SetGamingFanSpeed`, `SetGamingFanTable`, `SetBiosOptions` gibi yazıcı metodları yalnızca doğrulama sonrasında, kontrollü ve geri alınabilir şekilde test et.
3. **Termal ve Sistem Güvenliğini Kapatma:**
   - Fanları zorla `0 RPM` seviyesine kilitleme / durdurma.
   - Donanımın termal korumalarını (`Tctl`, `PROCHOT`, trip point) devre dışı bırakma.
   - VBS/HVCI, Windows Defender, Sürücü İmza Denetimi (Driver Signature Enforcement) veya Secure Boot kapatma.
   - Windows Update veya oyun anti-cheat uyumluluğunu bozacak değişiklikler yapma.
4. **Sürücü ve Üçüncü Taraf Kodu Güvenliği:**
   - `WinRing0.sys` gibi Microsoft Vulnerable Driver Blocklist'e girmiş ve CVE'li eski sürücüleri projeye dahil etme. Donanım erişimi imzalı PawnIO ve modülleri üzerinden yapılır. Kendi çekirdek sürücümüzü yazmıyoruz.
   - Üçüncü taraf kodlarını/sürücülerini lisans ve güvenlik incelemesi yapmadan çalıştırma/ekleme.
5. **dGPU Uyandırma Kuralı:**
   - Sensör döngüleri (özellikle `nvidia-smi`, NVAPI, DXGI adaptör sayımı, GPU motor sayaçları) uyuyan GTX 1650'yi sürekli uyandırmamalıdır. GPU sorgusu ekleyen her değişiklik PnP güç durumu üzerinden etkisi ölçülerek kabul edilir.
6. **Lisans Uyumu:**
   - Proje GPL-3.0-or-later'dır. GPL/LGPL/MIT/MPL kodu, özgün telif ve lisans başlığı korunarak ve kaynağı [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) tablosuna yazılarak alınabilir. Tescilli projelerden (Process Lasso, Fan Control, Autoruns) kod alınmaz. Yeni dosyalar `SPDX-License-Identifier: GPL-3.0-or-later` satırıyla başlar.
7. **Git kullanıcıdadır:** Ajanlar commit atmaz, push yapmaz ve bunları önermez. Değişen dosyaları söyleyip bırakır. Kullanıcı o mesajda açıkça isterse yapılır.
8. **Kalıcı Bağlam Güncelleme:**
   - Önemli teknik kararlar `ARCHITECTURE.md`'ye, donanım testleri `HARDWARE.md`'ye, araştırmalar `RESEARCH.md`'ye, aşama ilerlemeleri `ROADMAP.md` ve `CHANGELOG.md`'ye işlenir.

---

## 4. Kod tabanı ve doğrulama · 2026-12-03

C# çözümü `AdaptiveOS.Core` (`net10.0`, Win32 yok), `AdaptiveOS.Platform` (bütün Win32 erişimi), `AdaptiveOS.Service` (LocalSystem), `AdaptiveOS.Agent` (WPF tepsi) ve `AdaptiveOS.Cli` (tanı) projelerinden, ayrıca paketsiz iki test programından oluşur: `AdaptiveOS.Core.Tests` her yerde, `AdaptiveOS.Windows.Tests` yalnız Windows'ta koşar. Bağımlılık düzeni: [ARCHITECTURE.md](ARCHITECTURE.md#çözüm-düzeni--3-aralık-2026). Service ve Agent bugün iskelettir (CORE-03, CORE-04). SDK seçimi [global.json](global.json), ortak derleme ayarları [Directory.Build.props](Directory.Build.props) içindedir.

Her oturumda [Test-Project.ps1](tools/Test-Project.ps1) ile Release derlemesini, test programını ve `sample` komutunu doğrula. Ölçüm yolu değiştiğinde [kaynak kullanım ölçümünü](tools/Measure-Monitor.ps1) ve [Windows sayaçlarıyla karşılaştırmayı](tools/Compare-Telemetry.ps1) tekrarla. Eyleyici ekleyen her değişiklik uygula → geri oku → geri al → geri oku döngüsüyle cihazda sınanır.

**Geliştirme Mac'te, test Windows'ta yapılır.** Core ve platformdan bağımsız testler Mac'te koşar: `dotnet build AdaptiveOS.sln -c Release` ardından `dotnet run --project tests/AdaptiveOS.Core.Tests -c Release --no-build`. Win32 kodu Mac'te derlenebilir ama çalıştırılamaz. Windows'ta sınanması gereken her değişiklikte ajan kullanıcıya açıkça "Windows'ta test et" der ve şunları verir: hangi commit'in çekileceği, Acer'da çalıştırılacak PowerShell komutları, beklenen sonuç ve geri getirilecek çıktı (çıktılar `artifacts/` altına yazılır). Kart sonuç gelene kadar Doğrulamada sütununda kalır. Sonuç [HARDWARE.md](HARDWARE.md) içine tarihle işlenir.

## 5. Sonraki aşama

Oturumu devralırken [Kanban panosunda](KANBAN.html) önce açık kartları, ardından Hazır sütununu kontrol et. Kartın kimliğini koruyarak aynı dosyada ilgili sütuna taşı. Bir engel çıkarsa nedenini ve devam koşulunu karta yaz. Tamamlanan karta kanıt bağlantısı ekle ve panonun güncelleme tarihini yenile. Fazların kapsam ve kabul koşulları [ROADMAP.md](ROADMAP.md) içinde tutulur.

Önce çekirdek altyapı (çözüm ayrımı, journal, servis ve IPC), sonra süreç ve güç motorları gelir. Debloat denetimi altyapıdan sonra paralel ilerleyebilir. Belge üretmek geliştirmenin yerine geçmez: her faz çalışan, ölçülen ve geri alınabilen bir özellikle kapanır.

OEM metodu, EC ve SMU erişimi için [SAFETY.md](SAFETY.md) donanım bölümüne bak.
