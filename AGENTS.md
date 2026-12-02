# AGENTS.md — AdaptiveOS Geliştirme ve Oturum Rehberi

Bu dosya, **AdaptiveOS** projesi üzerinde çalışan tüm AI ajanları ve geliştiriciler için çalışma rehberidir. Teknik iddialar kaynak, ölçüm ve güncel cihaz gözlemleriyle sınanır. Yeni bir oturum başladığında önce bu dosyayı, ardından `ARCHITECTURE.md`, `HARDWARE.md`, `SAFETY.md` ve `ROADMAP.md` dosyalarını okuyarak kalınan yerden devam edilmelidir.

---

## 1. Proje Vizyonu ve Hedef

**AdaptiveOS**, Windows 11 üzerinde çalışan, açık kaynaklı, donanıma ve anlık kullanım senaryosuna göre sistemi dinamik olarak optimize eden hafif, modüler bir sistem optimizasyon ve telemetri yazılımıdır.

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
   - `WinRing0.sys` gibi Microsoft Vulnerable Driver Blocklist'e girmiş ve CVE'li eski sürücüleri projeye dahil etme.
   - Üçüncü taraf kodlarını/sürücülerini lisans ve güvenlik incelemesi yapmadan çalıştırma/ekleme.
5. **dGPU Uyandırma Kuralı:**
   - Sensör okuma döngüleri (özellikle `nvidia-smi` veya agresif NVAPI/WMI sorguları) uyuyan GTX 1650'yi sürekli uyandırmamalıdır. Prototip GPU arayüzü açmaz. İleride eklenecek gözlem yönteminin güç durumuna etkisi bağımsız ölçülmelidir.
6. **Lisans Uyumu:**
   - GPL-3.0 / LGPL-3.0 / tescilli (FanControl, Process Lasso) projelerden doğrudan kopyala-yapıştır yapma. Mimarilerden ve belgelenmiş arayüzlerden clean-room ilham al. Detaylar: [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md).
7. **Kalıcı Bağlam Güncelleme:**
   - Önemli teknik kararlar `ARCHITECTURE.md`'ye, donanım testleri `HARDWARE.md`'ye, araştırmalar `RESEARCH.md`'ye, aşama ilerlemeleri `ROADMAP.md` ve `CHANGELOG.md`'ye işlenir.

---

## 4. Çalışan prototip ve araçlar · 2026-12-02

C# çözümü bir CLI ve bir paketsiz test programından oluşur. SDK seçimi [global.json](global.json), ortak derleme ayarları [Directory.Build.props](Directory.Build.props) içindedir. Kurulum ve dağıtım bilgileri için [README.md](README.md) dosyasını kullan.

Her oturumda [Test-Project.ps1](tools/Test-Project.ps1) ile Release derlemesini, test programını ve `sample` komutunu doğrula. Ölçüm yolu değiştiğinde [kaynak kullanım ölçümünü](tools/Measure-Monitor.ps1) ve [Windows sayaçlarıyla karşılaştırmayı](tools/Compare-Telemetry.ps1) tekrarla.

## 5. Sonraki aşama

Oturumu devralırken [Kanban panosunda](KANBAN.html) önce açık kartları, ardından Hazır sütununu kontrol et. Kartın kimliğini koruyarak aynı dosyada ilgili sütuna taşı. Bir engel çıkarsa nedenini ve devam koşulunu karta yaz. Tamamlanan karta kanıt bağlantısı ekle ve panonun güncelleme tarihini yenile. Fazların kapsam ve kabul koşulları ROADMAP.md içinde tutulur.

İlk teslim salt okunur. Etkin güç planı kimliğinin snapshot'ı ve geri alma önizlemesi çalışır. Gerçek sistem geri alması henüz uygulanmamıştır. CLI standart kullanıcıyla çalışır. Yükseltilmiş teşhis yalnız elle, sabit sınıflar için ve gerektikçe çalıştırılır.

OEM metod çağrısı için cihaz ve BIOS'a uygun girdi, durum ve birim kanıtı gerekir. Aktif optimizasyon, UI veya hizmet eklemeden önce [ROADMAP.md](ROADMAP.md) ve [SAFETY.md](SAFETY.md) kabul koşullarına bak.
