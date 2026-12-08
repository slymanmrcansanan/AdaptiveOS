# AdaptiveOS yol haritası

Kapsam 3 Aralık 2026'da genişletildi: AdaptiveOS bir telemetri aracı değil, iş yükünü anlayıp kaynakları otomatik yöneten bir katmandır. Her faz çalışan, ölçülen ve geri alınabilen bir özellikle kapanır. Güncel iş durumu ve sıradaki kart: [Kanban panosu](KANBAN.html). Mimari: [ARCHITECTURE.md](ARCHITECTURE.md). Kurallar: [SAFETY.md](SAFETY.md).

## Faz 1 · Ölçüm prototipi · tamamlandı

CPU, bellek, AC/pil ve etkin plan okunuyor. CPU Windows PerfOS sayacıyla, bellek işletim sistemi envanteriyle karşılaştırıldı. Güç bildirimi, adaptif örnekleme aralığı, plan GUID snapshot'ı ve geri alma önizlemesi çalışıyor. Acer WMI şeması iki yetki düzeyinde sınandı. Kanıtlar: [HARDWARE.md](HARDWARE.md).

## Fazlar

| Faz | Kullanıcıya ulaşan sonuç | Kabul kanıtı |
|---|---|---|
| 2 · Çekirdek altyapı | Servis kurulur ve kaldırılır. Agent tepside durur, servise bağlanır. Panik kısayolu her şeyi geri alır. | Çözüm Core/Service/Agent/Cli olarak derlenir. Journal: kesinti, çifte uygulama, çakışma ve açılışta uzlaştırma testleri Core'da geçer. Kurulum → bir sahte eyleyici uygula → servisi öldür → yeniden başlat → geri al döngüsü cihazda geçer. |
| 3 · Süreç motoru | Ön plandaki uygulama öne alınır, arka plandaki ağır süreçler EcoQoS ve düşük önceliğe çekilir, senaryo bitince geri gelir. Kullanıcı kural yazabilir. | ETW süreç olayları ve ön plan kancası olay tabanlı çalışır. PID yeniden kullanımı testli. Derleme + tarayıcı + video karışık yükünde ön plan tepki süresi ve pil mW değeri, motor kapalı/açık tekrarlı ölçülür. Boşta servis CPU'su %0,1'in altında. |
| 4 · Güç motoru | AdaptiveOS'a ait Sessiz / Dengeli / Performans şemaları, AC/DC'de ayrı değerler. Boost, en yüksek işlemci durumu, EPP senaryoya göre değişir. | Şema yazımı geri okunur. Kullanıcının kendi planı değişmeden kalır. Boşta ve hafif yükte boost kapalı/açık fan davranışı, sıcaklık (varsa) ve pil mW karşılaştırılır. |
| 5 · Karar motoru ve arayüz | Idle, Desktop, Browser, Video, Build, WSL, Game ve BatterySaver senaryoları otomatik algılanır. Tepside "şu an neden bu profil" görünür. Kullanıcı bir senaryoyu sabitleyebilir. | Senaryo kaydıyla yeniden oynatılabilir testler: histerezis ve bekleme süresi sınır değerlerinde profil titremesi yok. Gerçek günlük kullanımda saatlik profil değişim sayısı ve yanlış sınıflandırmalar kaydedilir. |
| 6 · Deep debloat | Denetim ekranı: kurulu AppX, servis, görev, başlangıç girdisi ve isteğe bağlı bileşenler, son kullanım kanıtı ve önceki Win11Debloat ayarlarıyla karşılaştırma. Güvenli / Dengeli / Agresif profiller ve öğe bazında geri yükleme. | Önce salt okunur denetim cihazda doğrulanır. Sonra her profil sanal makinede ve geri yükleme noktasıyla cihazda uygulanır, geri alınır, durum ilk duruma eşit çıkar. Windows Update sonrası sürüklenme raporlanır. |
| 7 · Donanım | PawnIO ile CPU sıcaklığı ve paket gücü. SMU limitleri senaryoya bağlanır. Uygulama başına GPU tercihi. dGPU'yu uyanık tutan süreç bildirilir. Pilde ekran yenileme hızı düşer. | PawnIO HVCI açıkken yüklenir mi sınanır. SMU okumaları LHM/HWiNFO ile karşılaştırılır. Yazım yalnız varsayılanın altına, geri okunarak ve yeniden başlatma sonrası sıfırlanma kontrol edilerek yapılır. |
| 8 · Termal ve fan | Fan RPM gösterilir. Doğrulanırsa sessiz fan eğrisi uygulanır. Doğrulanmazsa termal hedef güç limitleriyle sağlanır. | `AcerGamingFunction` `Get` metodları EC okumasıyla eşleştirilir. `Set` yalnız geri dönüş yolu kanıtlandıktan sonra denenir. 0 RPM ve termal koruma devre dışı bırakma hiçbir koşulda yok. |
| 9 · Masaüstü deneyimi | Başlangıç yöneticisi, animasyon ve Explorer ayarları, pencere düzeni ve sanal masaüstü kısayolları, AutoHotkey ile çakışmayan kısayollar. | Her ayar journal üzerinden geri alınır. AHK betiğindeki kısayollar okunup çakışma raporlanır. Belgelenmemiş sanal masaüstü arayüzü build'e özgü bağdaştırıcıda tutulur. |

Faz 2’nin CORE-01–CORE-04 kartları Mac ve Acer doğrulamasıyla tamamlandı. Agent’ın ön plan ve tam ekran geçişleri ile fiziksel panik kısayolu Acer’da gözlendi. [CORE-03 cihaz kaydı](HARDWARE.md#core-03--acer-doğrulaması--2026-12-03) · [CORE-04 cihaz kaydı](HARDWARE.md#core-04--acer-masaüstü-doğrulaması--2026-12-03)

## Ürün öncelikleri · 2026-12-08

- DBL-03’te kaldırma engeli ve işlem sonucu artık yüklü uygulamalar penceresinde görülüyor. Bekleyen masaüstü işleminin sonradan doğrulanması pencere üzerinden sınandı. [Arayüz testi](tests/Test-InstalledAppsWindow.ps1)

- DBL-03’te masaüstü programlarının kaldırıcıları ortak seçimden başlatılabiliyor. Acer’da geçici bir program kaydı kaldırıldı, geri okundu ve yeniden kuruldu. Canlı Store kaldırma ve yeniden kurma çevrimi açık. [Cihaz deneyi](HARDWARE.md#dbl-acer-desktop-remove)

- 7 Aralık’ta DBL-01 ve DBL-03 ekranı masaüstü programlarına ve katalog dışındaki paketlere açıldı. Acer’da 87 ana kayıt, arama ve Windows’ta program seçimi doğrulandı. Canlı kaldırma ve yeniden kurulum ile makine geneli provizyon ve diğer debloat kaynaklarının denetimi açık. [Cihaz kaydı](HARDWARE.md#dbl-acer-installed-apps)

- DBL-01 ve DBL-03 için ilk AppX ekranı Acer’da altı isteğe bağlı uygulama buldu. Hesap bazında kaldırma ve Store üzerinden yeniden kurulum akışı geliştirildi. Canlı kaldırma ve yeniden kurulum, makine genelinde provizyon denetimi ve diğer debloat kaynakları açık. [Cihaz kaydı](HARDWARE.md#dbl-acer-appx)

- PROC-03, projenin kendi Release derlemesi ve 1080p video ile sınandı. Dört açık ve dört kapalı koşuda kural müdahale etmedi ve video kare düşürmedi. Uzun süren gerçek bir iş yükünde müdahalenin etkisi hâlâ açık. [Acer karşılaştırması](HARDWARE.md#proc-03-adaptiveos-video)

- PROC-03’ün kurulu derleme kuralı yalnız önceliği düşürüyor. Acer’da dört koşuda kapalı ortalaması 75,603 s, açık ortalaması 71,004 s oldu. İki açık koşuda öncelik geri geldi, bütün Windows örneklerinde EcoQoS `automatic` kaldı. Günlük karışık yükte etki ve kullanıcı tanımlı kurallar açık. [Karşılaştırma](HARDWARE.md#proc-03--yalnız-öncelikle-derleme-kısma--2026-12-03)

- PROC-02 tamamlandı. Arka plandaki derleme işçisinin doğrulanması, öncelik değişikliği ve geri alması kurulu LocalSystem servisinde geçti. [Acer kabulü](HARDWARE.md#proc-02-ve-proc-04--kurulu-uygulama-kabulü--2026-12-03)
- PROC-02’de öncelikler, EcoQoS ve CPU Sets geri alındı. Sahipli işçide affinity ve Job Object CPU tavanı doğrulandı. Servis journal’ından süreç ayarlarının geri alınması ayrı bir işlemde sınandı. [Öncelikler](HARDWARE.md#proc-02--öncelik-sınıfı--2026-12-03) · [İşçi tavanı](HARDWARE.md#proc-02--sahipli-işçide-cpu-tavanı-ve-affinity--2026-12-03) · [Kurtarma](HARDWARE.md#proc-02--süreç-journal-kurtarması--2026-12-03)
- AC-01’in servis ve sürücü denetimi CLI’de çalışıyor. Eyleyici korumaları ve oyun içi doğrulamalar süreç motoruyla ilerleyecek. [Acer envanteri](HARDWARE.md#ac-01--servis-ve-sürücü-envanteri--2026-12-03)
- İlk kullanıcı özelliği boşta arka plan yükü geçmişi. Fan hızının yükseldiği zaman aralığında süreç başına CPU ve disk kullanımı görülebilmeli. Cihazdan doğrulanmış sıcaklık ve fan RPM okumaları varsa aynı zaman çizelgesine eklenir.
- PROC-04 tamamlandı. Açık geçmiş penceresindeki önceki ölçümün yedi PID’si servis yanıtıyla eşleşti. Sıradaki ürün kartı PROC-03, uzun süren arka plan yükünde otomatik kısma ve yük azalınca geri almadır. [Masaüstü kabulü](HARDWARE.md#proc-02-ve-proc-04--kurulu-uygulama-kabulü--2026-12-03)
- PROC-01 tamamlandı. Acer’da süreç CPU ve G/Ç ölçümü ile iki oturumda canlı ETW başlangıç/bitiş doğrulandı. Kayıp sayacının artışıyla yeniden tarama testi geçti. [CPU ve G/Ç](HARDWARE.md#proc-01--süreç-ölçümü--2026-12-03) · [Canlı ETW kabulü](HARDWARE.md#proc-01-ve-proc-04--kurulu-servis-oturumu--2026-12-03)
- Deep debloat, uygulamaları ve provizyonlu paketleri seçerek kaldırmayı, başlangıç girdilerini, zamanlanmış görevleri, uygun servisleri ve isteğe bağlı Windows bileşenlerini kapsar. Uygulamadan önce öğe başına etki ve geri yükleme yolu gösterilir. [Güvenlik sınırları](SAFETY.md)
- Fan desteği önce referans Acer'da doğrulanır. Oyun başına profil ve isteğe bağlı maksimum fan, RPM okuması, kontrolü ve OEM otomatik moda dönüş cihazda sınandıktan sonra sunulur. Acer ve BIOS ayrıntıları Platform'da kalır.

## Bağımlılıklar ve paralel iş

- Faz 2 her şeyin önkoşuludur.
- Faz 2'den sonra Faz 3 ve Faz 4 paraleldir, Faz 5 ikisine dayanır.
- Faz 6'nın denetim kısmı Faz 2'den sonra bağımsız ilerler.
- Faz 7'nin okuma kısmı (PawnIO, sıcaklık) Faz 5'ten önce başlayabilir ve termal girdiyi karar motoruna erkenden verir.
- Faz 8, Faz 7'deki EC okumasına dayanır.

## Kararlar

| Konu | Karar · 2026-12-03 |
|---|---|
| Proje lisansı | GPL-3.0-or-later. GPL, LGPL, MIT ve MPL kodu başlıkları korunarak alınabilir. [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) |
| Geliştirme ve test ortamı | Kod Mac’te ve Windows üzerinde Acer’da geliştirilir. Windows’a özgü davranışlar Acer’da sınanır. Akış [AGENTS.md](AGENTS.md) bölüm 4’te. |
| Anti-cheat | Bütün büyük çekirdek anti-cheat'ler (Vanguard, EAC, BattlEye, EA Javelin, FACEIT ve diğerleri) kapsanır. Oyun sürecine dokunulmaz, çevresi yönetilir, PawnIO oyun sırasında kapatılır. [SAFETY.md](SAFETY.md#anti-cheat-uyumu) |

## Açık konular

| Konu | Neden önemli |
|---|---|
| Windows sürüm kanalı | Build 26300 bir Insider (önizleme) kanalına ait olabilir. Belgelenmemiş arayüzler build'e göre değişir ve anti-cheat'ler önizleme build'lerinde zaman zaman sorun çıkarır. Kanal Ayarlar → Windows Update → Windows Insider Programı sayfasından kontrol edilecek (Kanban K-04). |

## Faz 3 öncesi telemetri doğrulaması

F2-01–F2-03 Acer’da tamamlandı. Priz → pil → priz geçişlerinin ikisi de güç bildirimi üretti. Uykudan dönüşte ilk örnek alındı ve izleme normal aralığına döndü. Aynı güç planıyla hem prizde hem pilde, izleyici açıkken ve kapalıyken boşta sistem CPU’su ölçüldü. [Güç geçişleri ve pil/priz karşılaştırması](HARDWARE.md#f2-01-ve-f2-03--acer-doğrulaması--2026-12-03) · [Uyku kaydı](HARDWARE.md#f2--acer-toplu-koşusu--2026-12-03)
