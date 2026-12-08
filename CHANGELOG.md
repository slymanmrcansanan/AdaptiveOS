# CHANGELOG.md — AdaptiveOS Değişiklik Günlüğü

## DBL-03 · Tepsiden uygulama seçimi ve kaldırma sonucu · 2026-12-08

- Tepsi simgesine çift tıklayınca yüklü uygulamalar açılır. Seçilen kaydın kaldırma yöntemi veya engeli görünür. Başlatılan kaldırıcı, bekleyen seçim, hata ve doğrulanmış sonuç aynı pencerede izlenir. [Kullanım](docs/KULLANIM.md) · [Pencere testi](tests/Test-InstalledAppsWindow.ps1)

## Açık kaynak kullanım ve katkı belgeleri · 2026-12-08

- Türkçe ve İngilizce başlangıç adımları, kurulum yetkileri, uygulama kaldırma ve kurtarma yolları belgelendi. Katkıda bulunanlar için test seçimi, hata bildirimi, özel güvenlik bildirimi ve lisans kayıtları açıklandı. [Başlangıç](README.md) · [Katkı](CONTRIBUTING.md) · [Güvenlik](SECURITY.md)

## DBL-03 · Masaüstü programlarını AdaptiveOS’tan kaldırma · 2026-12-07

- Program seçimi, geri yükleme noktası ve yeniden kurulum kaynağı onayından sonra yayıncının kaldırıcısı açılır. Yenileme işlemi sonucu Windows’tan doğrular. Acer’da 57 masaüstü programı doğrudan seçime açıldı. [Acer kaldırma deneyi](HARDWARE.md#dbl-acer-desktop-remove)

## DBL-01 ve DBL-03 · Yüklü uygulama envanteri · 2026-12-07

- Tepsi ekranı masaüstü programları ile paketli uygulamaları listeliyor. Arama, tür filtresi ve Windows’un ilgili klasöründe uygulamayı seçme eklendi. Doğrudan kaldırma kataloğuna Hesap Makinesi, Not Defteri ve Ekran Alıntısı Aracı eklendi. [Acer ekran doğrulaması](HARDWARE.md#dbl-acer-installed-apps)

## DBL-01 ve DBL-03 · Seçimli uygulama kaldırma · 2026-12-04

- Tepsiye hesap bazında AppX denetimi, tek tek seçimle kaldırma ve uygulamaya özel Store geri yükleme bağlantısı eklendi. [Acer doğrulaması](HARDWARE.md#dbl-acer-appx)

## PROC-03 · Gerçek çözüm derlemesi ve video · 2026-12-04

- Acer’da AdaptiveOS çözümü arka planda yeniden derlenirken Edge’de 1080p video oynatıldı. Dört açık ve dört kapalı koşunun hiçbirinde kural müdahale etmedi veya tarayıcı kare düşürmedi. [Süreler ve servis kanıtı](HARDWARE.md#proc-03-adaptiveos-video)

## PROC-03 · Yalnız öncelikle derleme kısma · 2026-12-03

- Otomatik kural, arka plan derleme işçisinin önceliğini `BelowNormal` yapar. EcoQoS seçimi işçiye aittir. Servis, eski sürümün açık kalmış otomatik EcoQoS kayıtlarını başlangıçta geri alabilir.
- Acer’da aynı dört koşu tekrarlandı. Kapalıyken ortalama 75,603 s süren derleme, yalnız öncelik açıkken 71,004 s sürdü. İki açık koşuda da yük düşünce öncelik geri geldi. [Cihaz kaydı](HARDWARE.md#proc-03--yalnız-öncelikle-derleme-kısma--2026-12-03)

## PROC-03 · Otomatik derleme kısma · 2026-12-03

- İlk sürüm, sürdürülen CPU yükünde doğruladığı arka plan derleme işçisine düşük öncelik ve EcoQoS uyguluyordu. Yük düşünce, işçi ön plana geçince veya kullanıcı modu kapatınca kendi kayıtlarını geri alıyordu. Tepsi menüsüne aç/kapat ve CLI’ye `build-throttle` eklendi.
- Acer’da 87,711 saniyelik derlemede aynı işçinin kısılması ve geri alınması gözlendi. Kısa derleme müdahalesiz tamamlandı. [Cihaz ölçümü](HARDWARE.md#proc-03--otomatik-derleme-kısma--2026-12-03)
- Dört sabit iş yükü koşusunda kısma açıkken derleme ortalama %27,8 uzadı. Ön plan mesajının koşu p95 ortalaması 0,020 ms azaldı. İki açık koşuda da işçi ayarları yük bitince geri geldi.

## Kurulu tepsi uygulaması ve süreç motoru kabulü · 2026-12-03

- Acer’da normal servis ve tepsi kuruldu. İlk kurulumda süreç yükü geçmişi açılıyor ve ilk örnek gelince tablo doluyor. Tepsi simgesine çift tıklayarak aynı pencere tekrar açılabilir. Önceki zaman diliminin bütün PID’leri servis yanıtıyla eşleşti.
- Kurulu serviste MSBuild işçisinin önceliğini düşürüp geri alma geçti. PROC-02 ve PROC-04 tamamlandı. [Cihaz kaydı](HARDWARE.md#proc-02-ve-proc-04--kurulu-uygulama-kabulü--2026-12-03)

## PROC-02 · Derleme işçisi önceliği · 2026-12-03

- `process-lower-priority` seçili işçinin kurulu dosya yolunu, süreç kimliğini ve Windows koruma durumunu denetler. Journal, `Normal → BelowNormal` geçişini kaydeder ve işçi uygulama sırasında kapanırsa kaydı kapatır. Acer’da Windows geri okuması, yeniden deneme ve özgün önceliğin geri alınması doğrulandı. Kurulu servis kabulü Doğrulamada. [Cihaz kaydı](HARDWARE.md#proc-02--derleme-işçisi-önceliği--2026-12-03)

## PROC-02 · Arka plan derleme işçisi seçimi · 2026-12-03

- `process-candidates` komutu, servis örneğindeki CPU süresine göre aynı oturumun arka plan derleme işçilerini listeler. Ön plan, kapanmış süreç, yeniden kullanılmış PID ve eksik ölçüm regresyonları eklendi. Kurulu servisle canlı MSBuild işçisinin seçilmesi ve kapanınca elenmesi Acer’da doğrulandı. [Seçim deneyi](HARDWARE.md#proc-02--arka-plan-derleme-işçisi-seçimi--2026-12-03)
- PROC-01’in canlı ETW kabulü iki koşuda geçti. PROC-04’ün servis geçmişi ve erişim denetimi doğrulandı. [Toplu oturum](HARDWARE.md#proc-01-ve-proc-04--kurulu-servis-oturumu--2026-12-03)

## PROC-02 · Süreç journal kurtarması · 2026-12-03

- Servis başlangıç, panik geri alma ve çevrimdışı kaldırma yollarında kayıtlı süreci PID ve oluşturulma zamanıyla yeniden doğrular. Acer’da ayrı kurtarma işlemi beş ayarı geri aldı. Kapanmış hedef, eski PID kimliği ve dış değişiklik regresyonları geçti. [Cihaz kaydı](HARDWARE.md#proc-02--süreç-journal-kurtarması--2026-12-03)

## PROC-04 · Süreç yükü geçmişi · 2026-12-03

- Servise yaklaşık 15 dakikalık süreç geçmişi, CLI’ye `process-history`, Agent’a zaman seçimi ve CPU/G/Ç tablosu eklendi. Core testleri geçmişten düşen pencereyi, G/Ç ağırlıklı süreçlerin listede kalmasını ve IPC yanıt boyutunu sınar. [Acer kabulü](HARDWARE.md#proc-04--süreç-yükü-geçmişi--2026-12-03)
## PROC-02 · Sahipli işçide CPU tavanı ve affinity · 2026-12-03

- Sahipli çocuk sürece uygulanan CPU tavanı ve affinity maskesi journal üzerinden geri alındı. Otomatik kaynak ölçümleri `--job-cpu` deneyini de çalıştırıyor. [Acer ölçümü](HARDWARE.md#proc-02--sahipli-işçide-cpu-tavanı-ve-affinity--2026-12-03)

## PROC-02 · Süreç öncelik sınıfı · 2026-12-03

- G/Ç önceliği, bellek önceliği, EcoQoS ve varsayılan CPU Set seçimi aynı süreç kimliğiyle journal üzerinden uygulanıp geri alındı. `cpu-sets` komutu çekirdek, işlemci grubu ve son düzey önbellek eşlemesini verir.
- Platform, çağıranın verdiği süreç tutamacında öncelik sınıfını journal üzerinden okuyup yazabiliyor. Windows testinde uygulama ve yeniden açılan journal üzerinden geri alma doğrulandı. [Acer deneyi](HARDWARE.md#proc-02--öncelik-sınıfı--2026-12-03)

## AC-01 · Anti-cheat servis ve sürücü envanteri · 2026-12-03

- CLI’ye `anti-cheat-status` eklendi. Katalogdaki adlar için Windows servis yöneticisinden durum ve tür okunur. Acer’da beş kaydın durumu CIM ile eşleşti. [Cihaz kaydı](HARDWARE.md#ac-01--servis-ve-sürücü-envanteri--2026-12-03)

## PROC-01 · Süreç başlangıç ve bitiş olayları · 2026-12-03

- `process-events [saniye]` komutu ETW üzerinden PID ve oluşturulma zamanını izler. ETW olay/buffer kaybı veya tüketici kuyruğunda kayıp görüldüğünde güncel süreç listesi yeniden yayımlanır. Yükseltilmiş canlı test `just test-acer` koşusuna eklendi. [Cihaz kontrolü](HARDWARE.md#proc-01--etw-cihaz-kontrolü--2026-12-03)

## PROC-01 · Süreç başına CPU ve G/Ç · 2026-12-03

- `process-watch [adet]` ardışık, yaklaşık beş saniyelik süreç yükü pencerelerini JSONL olarak yazar. [Kayıt ve inceleme](docs/KULLANIM.md#hangi-süreç-cpu-veya-gç-kullanıyor)
- CLI’ye `process-sample` eklendi. Yaklaşık bir saniyede her süreç için CPU süresini, bir mantıksal CPU’ya göre yüzdeyi, okunan ve yazılan baytları verir. Acer’da ayrı bir sürecin 64 KiB okuması ve 256 KiB yazması CLI çıktısıyla eşleşti. [Cihaz kaydı](HARDWARE.md#proc-01--süreç-ölçümü--2026-12-03)

## F2-01 ve F2-03 · Acer doğrulaması · 2026-12-03

- `8d6ba76` koşusunda priz → pil ve pil → priz bildirimleri doğrulandı. Pilde boşta sistem CPU’su izleyici açıkken %8,44, kapalıyken %7,98 ölçüldü. Önceki priz ölçümüyle birlikte F2-03 karşılaştırması tamamlandı. [Cihaz kaydı](HARDWARE.md#f2-01-ve-f2-03--acer-doğrulaması--2026-12-03)

## F2 · Acer toplu koşu sonuçları · 2026-12-03

- F2-02 tamamlandı. Pil → priz bildirimi ve prizde boşta CPU/bellek ölçümü gözlendi. `just test` menüsüne priz geçişi ve pilde boşta koşuyu tekrar ölçmek için 2 seçeneği eklendi. [Acer kanıtı](HARDWARE.md#f2--acer-toplu-koşusu--2026-12-03)

## Acer test menüsü · 2026-12-03

- Windows’ta `just test`, otomatik kontroller ile F2 cihaz ölçümleri için Türkçe bir menü sunuyor. Fiziksel adımlar sarı istemlerle gösteriliyor. Kart bazında sonuç özeti ve ham ölçümler aynı `artifacts/acer-test.txt` dosyasına yazılıyor.

## F2-01–F2-03 · Toplu Acer telemetri testi · 2026-12-03

- F2-01’in ilk koşusunda ilk bildirim başarıyla geldi. Adaptörü çıkarma isteminden sonraki tüm örnekler `online` kaldı ve koşu 45 saniyede sona erdi. [Acer kaydı](HARDWARE.md#f2-01--acer-ilk-koşusu--2026-12-03)
- Acer için tek Release derlemesi ve tek günlükle priz geçişi, uyku sonrası örnekler ve CLI açık/kapalı boşta karşılaştırması eklendi. [Toplu test](docs/ACER-DOGRULAMA.md#f2--acer-telemetri-oturumu)

## F2-01 · Güç kaynağı geçiş testi · 2026-12-03

- Acer’da CLI izlerken yapılacak priz → pil → priz deneyi için bir PowerShell betiği eklendi. Betik başlangıç örneklerini ayrı kaydediyor, iki geçişte kaynak ve uyanma nedenini kontrol ediyor ve test revizyonuyla birlikte ham JSONL örneklerini günlüğe yazıyor. [Test adımları](docs/ACER-DOGRULAMA.md#f2--acer-telemetri-oturumu)
- Mac’te yerel paket kaynağıyla Release derlemesi 0 uyarı, 0 hata ve Core testleri 45/45. PowerShell betiğinin Acer koşusu bekleniyor.

## CORE-04 · Agent ve panik geri alma · 2026-12-03

- WPF tepsi agent’ı, etkileşimli oturum açılışı görevi ve olayla tetiklenen ön plan, boşta süre ve tam ekran örnekleri eklendi. CLI `session-status` aynı oturumun son örneğini gösterir. [Agent mimarisi](ARCHITECTURE.md#masaüstü-agentı)
- Tepsi menüsü, Ctrl+Alt+Shift+R ve `restore-all` serviste aynı yönetici yetkili geri alma işlemini çağırır. [Geri alma kuralları](SAFETY.md#kurtarma-yolları)
- Mac’te yerel paket kaynağıyla `RestoreSources=. just test` Release derlemesinde 0 uyarı ve 0 hata verdi. Core testleri 45/45 geçti.
- Toplu Acer koşusu CORE-03 servis döngüsünü ve CORE-04 görev, IPC ve geri alma kontrollerini aynı günlükte topluyor. Masaüstü geçişleri ve fiziksel kısayol aynı oturumda kaydedilecek. [Acer kabul akışı](docs/ACER-DOGRULAMA.md#core-03-ve-core-04--toplu-acer-doğrulaması)
- Acer’da görev, ilk oturum gözlemi ve CLI geri alma geçti. Kısayol testinde pencere araması doğrulanmış Agent PID’siyle süzülüp gizli pencere adını doğrudan `WM_GETTEXT` ile okuyacak şekilde düzeltildi. [Acer ara doğrulaması](HARDWARE.md#core-04--acer-ara-doğrulaması--2026-12-03)
- Acer’da ayrı Agent koşusu geçti. CLI ve `WM_HOTKEY` yoluyla yapılan iki geri alma journal ve test dosyasıyla doğrulandı. [Acer otomatik doğrulaması](HARDWARE.md#core-04--acer-otomatik-doğrulaması--2026-12-03)
- `5160830` ile Acer’da ön plan ve tam ekran geçişleri görüldü. Fiziksel Ctrl+Alt+Shift+R etkin kaydı sıfırladı ve geçici kurulum temiz kaldırıldı. CORE-04 tamamlandı. [Acer masaüstü doğrulaması](HARDWARE.md#core-04--acer-masaüstü-doğrulaması--2026-12-03)

## CORE-03 · Servis, kurulum ve IPC · 2026-12-03

- LocalSystem servisi SCM üzerinden çalışır, journal’ı açılışta uzlaştırır ve en son telemetriyi yerel named pipe üzerinden verir. Yönetici, kalıcı güvenli modu CLI’den sıfırlayabilir. [Servis mimarisi](ARCHITECTURE.md#windows-servisi-ve-ipc--3-aralık-2026)
- Kurulum için makine genelinde .NET 10 ve korumalı Program Files dizini kullanılır. Kaldırıcı önce servisi durdurur ve journal’ı geri alır. Doğrulama kurulumunda sahte eyleyici, korumalı dizinde tek bir dosyayla çalışır.
- Mac’te `just test` Release derlemesinde 0 uyarı ve 0 hata verdi. Core testleri 43/43 geçti. Acer’da `a1a3720` ile yetki kontrolleri, üç çökme sonrası güvenli mod ve kaldırma geçti. [Toplu Acer doğrulaması](docs/ACER-DOGRULAMA.md#core-03-ve-core-04--toplu-acer-doğrulaması)
- Acer’da normal servis kurulumu, canlı örnek, pipe ACL’si ve kaldırma gözlendi. Geçici yükseltilmemiş test görevi pilde çalışacak şekilde güncellendi. Zaman aşımında Görev Zamanlayıcı’nın son çalışma bilgisi yazılır. [Acer ara doğrulaması](HARDWARE.md#core-03--acer-ara-doğrulaması--2026-12-03)
- Pilli koşuda `CORE-03 service validation passed.` görüldü ve kart tamamlandı. [Acer doğrulaması](HARDWARE.md#core-03--acer-doğrulaması--2026-12-03)

## CORE-02 · Journal ve hakem · 2026-12-03

- Core, sahte eyleyiciyle atomik journal yazımı, kaynak başına tek sahiplik, açılışta uzlaştırma ve ters sırada geri alma sağlıyor. Harici değişiklikler `conflict` kaydediliyor. Windows eyleyicileri ve servis entegrasyonu sonraki kartlarda. [Journal mimarisi](ARCHITECTURE.md#journal-ve-geri-alma)
- Mac'te `just test` 0 uyarı, 0 hata ve 43/43 Core testiyle geçti. Core testleri 30 tekrarlı koşuda geçti. Ayrı süreç deneyi uygulama öncesi, uygulama sonrası ve geri alma sırasında süreci sonlandırıp kaydı yeniden açtı ve üçünde de özgün değere ulaştı.
- Acer'da `1290c5f` ile Release derlemesi, Core 43/43 ve Windows 9/9 testleri geçti. CLI ile Windows CPU sayaçlarının farkı 0,02 yüzde puanı, toplam bellek aynı. [Cihaz kaydı](HARDWARE.md#core-02--acer-doğrulaması--2026-12-03)
- Acer gerektiren kartlar tek cihaz oturumunda toplu doğrulanacak. [Test akışı](AGENTS.md#4-kod-tabanı-ve-doğrulama--2026-12-03)

## CORE-01 · Çözüm ayrımı · 2026-12-03

- Tek CLI projesi `AdaptiveOS.Core` (`net10.0`, Win32 yok), `AdaptiveOS.Platform` (Win32 sensörleri, kitaplık), `AdaptiveOS.Service` ve `AdaptiveOS.Agent` (WPF) iskeletleri ve ince `AdaptiveOS.Cli` olarak bölündü. Dosyalar `git mv` ile taşındı, davranış ve CLI JSON çıktısı aynı. Düzen ve gerekçe [ARCHITECTURE.md](ARCHITECTURE.md#çözüm-düzeni--3-aralık-2026) içinde.
- Test programı ikiye ayrıldı: `AdaptiveOS.Core.Tests` (26 mevcut test + JSONL alan sözleşmesi + iki Core sınır testi) ve yalnız Windows'ta koşan `AdaptiveOS.Windows.Tests` (9 salt okunur duman testi). Ortak yardımcı `tests/Shared/TestRunner.cs`. [Test-Project.ps1](tools/Test-Project.ps1) ikisini de çalıştırır.
- Mac'te Release derlemesi 0 uyarı, 0 hata, Core testleri 29/29 geçti. Core'a bilerek eklenen `Registry` çağrısı CA1416 ile derlemeyi, `DllImport` ise Core testini kırdı.
- `PlanSnapshot.SaveNew` Unix'te aynı kullanıcıya ait süreçlerin yayınlama adımını sıralıyor. Başlangıç revizyonunda `concurrent publication` 100 koşunun 36'sında birden fazla başarılı yazıcı gördü. Düzeltmeyle Mac'te `just test` ve 300/300 tekrarlı Core test koşusu geçti. Ayrı süreçlerle yapılan 25 denemenin her birinde tek yazıcı kazandı ve kazananın verisi dosyada kaldı. Kilidi tutan süreç sonlandırıldığında bekleyen yazıcı kaydı tamamladı.
- Acer'da `f78a153` ile Release derlemesi, Core 29/29 ve Windows 9/9 testleri geçti. Canlı ölçümde CLI ile Windows CPU sayaçlarının farkı 0,01 yüzde puanı, toplam bellek aynı. [Cihaz kaydı](HARDWARE.md#core-01--acer-doğrulaması--2026-12-03)

## Lisans, test akışı ve anti-cheat · 2026-12-03

- Proje GPL-3.0-or-later ile lisanslandı. [LICENSE](LICENSE) eklendi, kaynak ve betiklerin ilk satırına SPDX başlığı kondu. Kod alma kuralları [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) içinde.
- Geliştirme Mac'te, Windows'a özgü testler kullanıcının Acer'ında. Akış [AGENTS.md](AGENTS.md) bölüm 4'te. `global.json` en düşük SDK'yı 10.0.400 yaptı (Mac 10.0.403, Acer 10.0.404), `EnableWindowsTargeting` ile çözüm Mac'te derleniyor. Mac'te Release derlemesi 0 uyarı, 26 test geçti.
- Ajanların commit/push yapmaması ve önermemesi [AGENTS.md](AGENTS.md) kurallarına eklendi.
- Bütün büyük çekirdek anti-cheat'leri kapsayan uyum kuralları ve ad deseni listesi [SAFETY.md](SAFETY.md) içine, AC-01 kartı Kanban'a eklendi.

## Kapsam genişletme · 2026-12-03

- Proje telemetri aracından adaptif sistem yönetim katmanına genişletildi. Kişisel kullanım kararıyla yönetici, LocalSystem servisi ve imzalı PawnIO sürücüsü serbest bırakıldı. Termal, EC, SMU ve Windows bütünlüğü kuralları korundu.
- Mimari Core / Service / Agent / Cli olarak yeniden tanımlandı. Karar döngüsü, hakem, modül listesi ve journal sözleşmesi [ARCHITECTURE.md](ARCHITECTURE.md) içinde.
- [SAFETY.md](SAFETY.md) yetki modeli, A/B/C değişiklik sınıfları, journal protokolü ve kurtarma yollarıyla yeniden yazıldı.
- [RESEARCH.md](RESEARCH.md) içine 15 referans projenin lisans, yetenek ve yeniden kullanım matrisi ile Win11 yapılabilirlik notları eklendi.
- [ROADMAP.md](ROADMAP.md) dokuz faza, [KANBAN.html](KANBAN.html) modül kartlarına ve karar bekleyen konulara göre yeniden düzenlendi. F3-01, F4-01 ve F5-01 yeni kartlara birleştirildi.
- [PROJE-KAPSAMI.html](PROJE-KAPSAMI.html) yeni kapsama göre yeniden yazıldı, sayfa arka plan rengi düzeltildi.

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
