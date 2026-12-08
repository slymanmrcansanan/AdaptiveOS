# AdaptiveOS mimarisi

AdaptiveOS, Windows 11'de sistem ve süreç yükünü ölçer. CLI, yerel servis ve masaüstü Agent'ı bu ölçümleri kullanır. Servis yönettiği ayarları işlem günlüğüne kaydeder. Aşağıdaki süreç modeli ayrıca hedeflenen sınıflandırıcıyı, güç ve donanım modüllerini gösterir. Kartların kabul durumu ile çalışan sürümün giriş noktaları ayrı belgelerde izlenebilir. [Yol haritası](ROADMAP.md) · [Kullanım](README.md)

Proje, kişisel bir Windows bilgisayarının yönetimi için geliştiriliyor. Kurulu sürüm yönetici yetkili bir Agent ve LocalSystem servisi kullanır. İmzalı PawnIO sürücüsü donanım yol haritasındadır. [Donanım ve sistem bütünlüğü kuralları](SAFETY.md)

## Süreç modeli

```
┌──────────────────────── Kullanıcı oturumu ────────────────────────┐
│ AdaptiveOS.Agent (WPF tepsi, kullanıcı belirteci)                 │
│  • ön plan olayı (SetWinEventHook)   • boşta/girdi (GetLastInput) │
│  • tam ekran/QUNS durumu              • kısayollar, panik geri al │
│  • arayüz: durum, karar açıklaması, kurallar, debloat denetimi    │
└───────────────▲───────────────────────────────────────────────────┘
                │ named pipe \\.\pipe\AdaptiveOS (ACL: SYSTEM + etkileşimli kullanıcı)
┌───────────────▼──────────── Oturum 0 · LocalSystem ───────────────┐
│ AdaptiveOS.Service                                                │
│  Sensörler ─► Sınıflandırıcı ─► Karar motoru ─► Hakem ─► Eyleyiciler│
│      ▲                                              │             │
│      └──────────── Sonuç ölçümü ◄── Journal ◄───────┘             │
└───────────────┬───────────────────────────────────────────────────┘
                │ PawnIO kullanıcı kütüphanesi (yalnız doğrulanmış modüller)
        ┌───────▼────────┐
        │ PawnIO sürücüsü │  RyzenSMU / AMD SMN / EC okuma modülleri
        └────────────────┘
```

| Bileşen | Sorumluluk | Neden ayrı |
|---|---|---|
| `AdaptiveOS.Core` | Modeller, kural ve durum makinesi, journal biçimi, hakem. Win32 çağrısı içermez. | Platformdan bağımsız test edilir. Mac'te de derlenip sınanabilir. |
| `AdaptiveOS.Platform` | Bütün Win32, kayıt defteri ve kimlik erişimi: sensörler, bildirimler, ileride eyleyiciler. Kitaplıktır, kendi başına çalışmaz. | Service ve Cli aynı sensör ve eyleyici kodunu kullanır. Kod iki süreç arasında değişmeden taşınır. |
| `AdaptiveOS.Service` | Sensörler, eyleyiciler, karar döngüsü, journal'ın diskteki kopyası, açılışta kurtarma. | Başka kullanıcıların ve servislerin süreçleri, güç şemaları, AppX provizyonu, SMU ve servis ayarları yönetici/SYSTEM ister. |
| `AdaptiveOS.Agent` | Ön plan penceresi, kullanıcı varlığı, tam ekran durumu, tepsi arayüzü, kısayollar. | Pencere kancaları ve masaüstü yalnız kullanıcı oturumunda çalışır. Oturum 0 masaüstü göremez. |
| `AdaptiveOS.Cli` | Tanı, tek seferlik ölçüm, servis yokken geliştirici modunda eyleyicileri doğrudan çağırma, journal inceleme. | Bugünkü CLI bu rolü sürdürür. |
| `tools/` | Kurulum/kaldırma, cihaz deneyleri, ölçüm karşılaştırmaları. | Elle çalıştırılır. |

Agent, oturum açılışında en yüksek yetkiyle çalışan bir zamanlanmış görevle başlar. Servis, agent bağlı değilken son bilinen senaryoyu korur, ön plan bilgisine bağlı kuralları askıya alır.

### Çözüm düzeni · 3 Aralık 2026

| Proje | Hedef | Bağımlılık |
|---|---|---|
| `src/AdaptiveOS.Core` | `net10.0` | — |
| `src/AdaptiveOS.Platform` | `net10.0-windows` | Core |
| `src/AdaptiveOS.Service` | `net10.0-windows`, exe | Core, Platform |
| `src/AdaptiveOS.Agent` | `net10.0-windows`, WPF | Core |
| `src/AdaptiveOS.Cli` | `net10.0-windows`, exe | Core, Platform |
| `tests/AdaptiveOS.Core.Tests` | `net10.0` | Core. Mac'te ve Windows'ta koşar. |
| `tests/AdaptiveOS.Windows.Tests` | `net10.0-windows` | Core, Platform. Windows sensörleri ve testin kendi sürecinde journal ile uygulama/geri alma kontrolleri. |

`Platform` ayrı bir kitaplıktır, çünkü Cli'nin rolü servis yokken eyleyicileri doğrudan çağırmaktır. Sensör ve eyleyici kodu Service'in exe'sinde kalsaydı Cli bir exe'ye bağımlı olurdu. Agent `Platform`'a bağlanmaz. Pencere kancaları Agent içindedir. Agent, Platform derlemesine başvurmadan yerel pipe istemcisinin aynı kaynak dosyasını derler.

Core sınırı iki yerde korunur. Core `net10.0` hedeflediği için Windows'a özgü bir API (`Registry`, `WindowsIdentity`) CA1416 uyarısı verir ve uyarılar hata sayıldığından derleme kırılır. P/Invoke bu analizörden geçebildiği için Core testlerinden biri derlemedeki bütün `extern` metodları arar ve bulursa başarısız olur. İkisi 3 Aralık'ta bilerek eklenen bir ihlalle sınandı.

`TelemetrySample` örnek kaydı Core'dadır. Alan adları ve sırası `tools/` betiklerinin okuduğu JSONL sözleşmesidir ve Core testiyle sabitlenir. Örnekleme döngüsü (`TelemetryMonitor`) örneği bir geri çağırmaya verir: Cli standart çıktıya yazar, Service son örneği IPC durum yanıtında sunar.

## Windows servisi ve IPC · 3 Aralık 2026

- **Yaşam döngüsü.** SCM, makineye kurulu .NET 10 ile `AdaptiveOS.Service.dll` dosyasını LocalSystem olarak başlatır. Servis journal’ı açıp uzlaştırır, named pipe’ı oluşturur, sonra SCM’ye hazır olduğunu bildirir. Durdurma ve Windows kapanışı telemetriyi ve pipe beklemelerini iptal eder. Kod .NET ve Windows API’lerini kullanır. [SCM durum geçişleri](https://learn.microsoft.com/en-us/windows/win32/services/service-status-transitions)
- **IPC sınırı.** `\\.\pipe\AdaptiveOS` tek sunucu örneğidir. LocalSystem sahibi ve tam yetkilidir. Yerel etkileşimli oturumların okuma ve yazma hakkı pipe örneği oluşturma iznini içermez. Network SID için erişim reddedilir. İstemci pipe sahibini denetler ve kimlik belirleme düzeyini kullanır. Sunucu, yönetici işlemlerinde Windows’un verdiği istemci belirtecini sorgular. [Named pipe erişim hakları](https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights)
- **Mesaj biçimi.** İstek iki baytlık sürüm ve komut başlığıyla başlar. Agent’ın oturum bildirimi ayrıca 10 bayt, geçmiş sorgusu 16 bayt taşır. Yanıt dört baytlık küçük uçlu uzunluk ve en fazla 16 KiB UTF-8 JSON içerir. Bağlantı tek isteğe ayrılır ve I/O süresi beş saniyeyle sınırlıdır. Erişebilen oturumlar son örneği ve journal durumunu okuyabilir. Makine genelinde süreç geçmişi, güvenli moddan çıkış, panik geri alma, oturum bildirimi ve doğrulama yazımları yükseltilmiş belirteç ister.
- **Dosyalar ve kurtarma.** Servis ve `data` dizini `%ProgramFiles%\AdaptiveOS` altında SYSTEM ve yerel yöneticilerin yazabildiği ACL’yi kullanır. SCM beklenmedik çıkışta yeniden başlatır. Düzgün duruş sayacı sıfırlar. Düzgün duruş olmadan üçüncü kesintinin ardından servis kalıcı güvenli moda geçer, journal’ı geri alır ve doğrulama yazımlarını durdurur. Yönetici CLI’den güvenli modu sıfırlayabilir. [SCM kurtarma yapılandırması](https://learn.microsoft.com/en-us/dotnet/core/extensions/windows-service)
- **Kaldırma.** Kaldırıcı Agent görevini ve servisi durdurur, otomatik başlatmayı engeller ve kurulu kodla çevrimdışı geri alma yapar. Geri alma doğrulanınca SCM kaydı ve kurulum dizini silinir. Geri alma hata verdiğinde veya journal’da çakışma kaldığında dosyalar korunur.

## Masaüstü agent’ı

- Normal kurucu, korumalı veri dizinine tek kullanımlık `show-history-once` dosyasını koyar. Agent ilk açılışta bu dosyayı tüketir ve süreç yükü geçmişini gösterir. Tepsiden **Süreç yükü geçmişi** ile bu pencereye tekrar ulaşılır. Sol çift tık ve **Yüklü uygulamalar…** menü öğesi aynı uygulama listesini açar veya açık pencereyi öne getirir. Geçmiş penceresi ilk örneği beklerken kapanırsa bekleme iptal edilir.
- Kurucu, yükseltilen hesabın etkileşimli oturumu için `AdaptiveOS Agent` görevini kaydeder. Görev en yüksek yetkiyle ve parola saklamadan çalışır. Yalnız SYSTEM ve yöneticiler görev ile Program Files altındaki kurulum dosyalarını değiştirebilir. Yerel betik çalıştırıcısı, yönetilen süreç yüklenmeden önce devralınan ortamı temizler. [Görevin güvenlik bağlamı](https://learn.microsoft.com/en-us/windows/win32/taskschd/security-contexts-for-running-tasks)
- Agent, `EVENT_SYSTEM_FOREGROUND`, ön plan iş parçacığının pencere konumu ve Windows kullanıcı varlığı bildirimleriyle örnek alır. Olay anındaki boşta kalma süresi `GetLastInputInfo` ile okunur. Tam ekran, kabuk Direct3D durumu ve ön plan pencere çerçevesinin monitörü kaplamasıyla belirlenir. Kilit ve oturum bağlantısı Windows bildirimlerinden gelir. Tepsi sürecinde düzenli sorgu yoktur. [Ön plan olayları](https://learn.microsoft.com/en-us/windows/win32/api/winauto/nf-winauto-setwineventhook) · [Kullanıcı varlığı](https://learn.microsoft.com/en-us/windows/win32/power/power-setting-guids) · [Kabuk durumu](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ne-shellapi-query_user_notification_state)
- Servis, Windows’un pipe üzerinden verdiği oturum ve gönderen süreç kimliğini kullanır. Her oturumdan son örnek bellekte tutulur. `session-status` aynı oturumun örneğini ve UTC gözlem zamanını gösterir. Gönderen süreç kapanınca örnek tanı yanıtından düşer. Sonraki masaüstü olayı, servis yeniden başlamışsa örneği tekrar gönderir.
- **Ctrl+Alt+Shift+R**, tepsi menüsü ve CLI `restore-all` aynı servis işlemini çağırır. Servis etkin kayıtları ters sırada geri alıp okur. Dışarıdan değiştirilmiş değerler korunur ve CLI çakışmada 3 ile çıkar. [Kısayol bildirimi](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-hotkey)

## Store uygulamalarını ve masaüstü programlarını kaldırma

Yüklü uygulamalar ekranı, geçerli hesabın paketlerini aile kimliğine göre birleştirir. Başlat menüsündeki paket kimliklerini okunabilir ada eşler. Programlar ve Özellikler'in sanal klasörü (`shell:ChangeRemoveProgramsFolder`) masaüstü programlarının adını, yayıncısını, kurulum konumunu, sürümünü ve eylemlerini sağlar. Bir kaynağın okunamaması görünümde bildirilir ve okunabilen kayıtlar listelenir. Katalog dışındaki paketli kullanıcı uygulaması Başlat menüsündeki tam kimliğiyle Windows’un Uygulamalar klasöründe seçilir. Arama ve filtreler bellekteki envanter üzerinde çalışır.

Masaüstü kaldırmada aynı hesaba ait Explorer masaüstünün otomasyon nesnesi kullanılır. Onaydan sonra program kimliği, sürüm, menü eylemi ve önceki işlem kimliği tekrar okunur. Türkçe ve İngilizce Kaldır ile Kaldır/Değiştir eylemleri tanınır. Korunan ve mükerrer kimlikler elenir. Program, sağladığı kaldırıcıyla çalışır. Onaylanan yeniden kurulum kaynağı ve geri yükleme noktası ilk olarak korumalı işlem günlüğüne yazılır. Kaldırıcı açılıp kayıt hâlâ görünüyorsa toplu seçim duraklar. Yönetici penceresindeki yenileme işlemi, tamamlanan dış sihirbazların kayıtlarını güncel envanterden doğrular. [Windows Shell eylemi](https://learn.microsoft.com/en-us/windows/win32/shell/folderitemverb-doit)

Tepsi penceresi, aynı kullanıcı oturumunda kurulu Windows PowerShell 5.1 AppX modülünü yalnız pencere açıkken istek üzerine çağırır. Denetim paket ailesini, demet kimliğini, bağımlılıkları ve sistemin kaldırma bayraklarını karşılaştırır. Yazım yalnız katalogdaki tam kimliklere ve kullanıcının işaretlediği sürüme uygulanır. Katalog, işlev açıklamasını ve Microsoft Store ürün kimliğini taşır. Katalog üyeliği uygulamanın kullanım sıklığı hakkında bilgi vermez.

Bu C sınıfı işlemin kaydı, korumalı servis veri dizininde hesap SID’sine göre ayrılır. Yazım öncesi tam paket adı, Store kaynağı ve geri yükleme noktası numarası diske yazılır. Kaldırmadan sonra hesap kaydı tekrar okunur. Sonraki denetim, kesintiden veya harici yeniden kurulumdan sonraki durumu Windows’tan okur. Kullanıcı kaldırılan uygulamayı Store sayfasından yeniden kurabilir. Genel servis geri alma işlemi süreç ve servis ayarları içindir. [Microsoft AppX kaldırma](https://learn.microsoft.com/en-us/powershell/module/appx/remove-appxpackage) · [Store ürün bağlantıları](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-store-app)

## Karar döngüsü

**Ölç → Sınıflandır → Karar ver → Uygula → Sonucu ölç → Gerekirse geri al.**

1. **Sensörler** olay tabanlıdır. Periyodik örnekleme yalnız olayla bulunamayan değerler içindir ve aralığı senaryoya göre değişir (boşta 5 s, etkin 1 s).
2. **Sınıflandırıcı** sensör anlık görüntüsünden bir senaryo üretir: `Idle`, `Desktop`, `Browser`, `Video`, `Build`, `Wsl`, `Game`, `BatterySaver`. Her senaryonun giriş ve çıkış eşiği ayrıdır (histerezis). Bir senaryo en az bekleme süresi (dwell) dolmadan değişmez.
3. **Karar motoru** senaryo + güç kaynağı + termal durum + kullanıcı sabitlemesinden bir hedef durum çıkarır: her kaynak için istenen değer.
4. **Hakem** çakışmaları çözer. Öncelik: kullanıcı sabitlemesi > güvenlik (termal acil durum, pil kritik) > senaryo > varsayılan. Her kaynağın tek sahibi vardır. İki modül aynı kaynağa yazamaz.
5. **Eyleyiciler** yalnız hedef ile mevcut durum farklıysa yazar. Her yazım önce journal'a özgün değerle kaydedilir, sonra uygulanır, sonra geri okunur.
6. **Sonuç ölçümü** kararın etkisini kayda alır: pil deşarj hızı (mW), ön plan sürecinin CPU payı, SMU sıcaklık/güç (varsa). Etki beklenenin tersiyse kural geri alınır ve bekletilir.

Her karar insan okunur bir açıklama üretir: "Game senaryosu, çünkü ön planda tam ekran D3D ve dGPU yükü %62. Arka plan 14 süreç EcoQoS'a alındı." Arayüz ve CLI bu kaydı gösterir.

## Modüller

| Kod | Modül | Kaynaklar | Windows / donanım arayüzü |
|---|---|---|---|
| CORE | Journal ve geri alma | Tüm eyleyiciler | Atomik dosya yazımı, açılışta uzlaştırma, kaldırmada tam geri dönüş |
| SENS | Sensörler | — | `GetSystemTimes`, `NtQuerySystemInformation(SystemProcessInformation)`, ETW Microsoft-Windows-Kernel-Process, `IOCTL_BATTERY_QUERY_STATUS`, `PowerRegisterSuspendResumeNotification`, güç ayarı bildirimleri, `DEVPKEY_Device_PowerData`, GPU motor sayaçları (dGPU uyandırma etkisi ölçülerek) |
| PROC | Süreç yönetimi | Süreç önceliği, G/Ç ve bellek önceliği, EcoQoS, CPU Sets, affinity, CPU tavanı | `SetPriorityClass`, `SetProcessInformation(ProcessPowerThrottling / ProcessMemoryPriority)`, `NtSetInformationProcess(ProcessIoPriority)`, `SetProcessDefaultCpuSets`, Job Object CPU rate control |
| PWR | Güç yönetimi | AdaptiveOS'a ait güç şemaları, etkin şema, ekran yenileme hızı | `PowerDuplicateScheme`, `PowerWriteACValueIndex/DCValueIndex`, `PowerSetActiveScheme`, boost modu, en yüksek işlemci durumu, EPP, çekirdek park, `PowerRegisterForEffectivePowerModeNotifications`, DisplayConfig |
| SMU | AMD SMU | STAPM, fast/slow PPT, Tctl limiti | PawnIO RyzenSMU modülü. Cihazda doğrulanmadan yazım yok. |
| GPU | Grafik | Uygulama başına GPU tercihi, dGPU uyanıklık bekçisi | `HKCU\Software\Microsoft\DirectX\UserGpuPreferences`, PnP güç verisi |
| FAN | Termal ve fan | Fan profili (doğrulanırsa) | Acer `root\wmi` `AcerGamingFunction`, EC okuma (PawnIO) |
| DBL | Deep debloat | AppX, servis başlangıç türü, zamanlanmış görevler, başlangıç girdileri, isteğe bağlı özellikler, politika kayıtları | WinRT `PackageManager`, `ChangeServiceConfig`, Task Scheduler COM, `StartupApproved`, DISM API, SRUM, BAM, Prefetch |
| UX | Masaüstü deneyimi | Animasyonlar, Explorer ayarları, pencere yerleşimi, sanal masaüstleri | `SystemParametersInfo`, `IVirtualDesktopManager`, AHK kısayol çakışma denetimi |

Modüller ortak bir eyleyici arayüzü uygular: `Read()`, `Plan(target)`, `Apply(plan)`, `Verify()`, `Revert(journalEntry)`. Yeni modül eklemek karar motorunu değiştirmez.

Modül tasarımında SOLID ilkelerini mevcut proje sınırları içinde uygularız. Sensörler ölçer, Core karar verir, eyleyiciler kendi kaynaklarında değişikliği uygular ve doğrular. Ortak arayüzü karar motorunun kullandığı işlemlerle sınırlı tutarız. Yeni bir soyutlama ancak somut bir bağımlılığı ayırmak veya mevcut kullanımların paylaştığı davranışı birleştirmek gerektiğinde eklenir.

Fan desteği ilk etapta referans Acer modeline odaklanır. Modele ve BIOS'a özgü erişim `AdaptiveOS.Platform` içinde kalır. Core, fan özelliğinin kullanılabilirliğini Platform'un bildirdiği yetenekle değerlendirir.

## Dil ve araç zinciri

| Karar | Gerekçe |
|---|---|
| C# / .NET 10 tüm bileşenlerde | Gereken Win32, COM, WinRT ve NT arayüzleri P/Invoke ile çağrılabiliyor. Tek araç zinciri bakım maliyetini düşürür. |
| Servis ve agent için Native AOT adayı | Uzun süre çalışan süreçlerde başlangıç ve bellek maliyeti ölçülür. JIT sürümüyle karşılaştırılmadan zorunlu değil. |
| NT yapı tanımları için System Informer `phnt` (MIT) referansı | Belgelenmemiş ama kararlı NT yapılarının doğru düzenini sağlar. Kullanılan tanımlar lisans bildirimiyle kaydedilir. |
| Rust/C++ yalnız ölçülmüş gerekçeyle | Örnek: ETW gerçek zamanlı tüketimin C# maliyeti hedefi aşarsa küçük bir yerel tüketici DLL. |
| Çekirdek sürücüsü yazmıyoruz | Donanım erişimi imzalı PawnIO ve onun modülleri üzerinden. WinRing0 ve test imzası yok. |

## Masaüstü arayüzü kararı · 2 Aralık 2026

**Agent arayüzü için WPF seçildi.** İhtiyaç bir bildirim alanı simgesi, kısa bir menü ve istek üzerine açılan pencerelerdir. Referans makinede bulunan .NET 10 Desktop Runtime hem WPF'yi hem Windows Forms `NotifyIcon` bileşenini içerir. [Microsoft .NET Desktop Runtime](https://learn.microsoft.com/en-us/dotnet/core/install/windows) · [NotifyIcon](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.notifyicon?view=windowsdesktop-10.0)

Pencere kapalıyken agent yalnız olay bekler. Canlı grafikler pencere açıkken servisten akış olarak alınır. Pencere kapanınca abonelikler bırakılır. WPF maliyeti ölçümde hedefi aşarsa aynı arayüz WinUI 3 ile karşılaştırılır.

## Ölçüm sözleşmesi

- `process-candidates` için servis, mevcut 15 saniyelik örnekleyicinin son tam penceresini bellekte tutar. Yükseltilmiş istemci sorguladığında Agent’ın aynı oturumdaki son ön plan bildirimini ve güncel Windows süreç listesini karşılaştırır. Ön plan kimliği doğrulanabiliyorsa, oturumdaki derleme işçilerini PID, oluşturulma zamanı ve çalıştırılabilir dosya adıyla eşleştirir. CPU süresi pozitif ve sayaçları geçerli olanları CPU süresine, eşitlikte PID’ye göre sıralar. Süresi veya yaşı 30 saniyeyi aşan pencere seçim dışıdır. Aday tespiti süreçlere tutamaç açmaz. Yürütülebilir adı yalnız önizleme için kullanılır.

- Servis her 15 saniyede bir süreçlerin CPU ve G/Ç sayaçlarını karşılaştırır. Son 60 pencere RAM’de tutulur. Pencere başına CPU’da ve G/Ç’de ilk beşe giren süreçler PID + oluşturulma zamanı üzerinden birleştirilir. Geçmiş sorgusunun 16 baytlık GUID yükü boş GUID için zaman listesini, seçili GUID için tek pencereyi döndürür. Makine genelindeki süreç adları yükseltilmiş istemciye sunulur. Agent, pencere açıldığında, kullanıcı bir zaman seçtiğinde veya Yenile’ye bastığında sorgu yapar.
- Süreç olayları istek üzerine açılan `AdaptiveOS.ProcessEvents` ETW oturumundan gelir. Tüketici `Microsoft-Windows-Kernel-Process` sağlayıcısının süreç anahtarına abone olur. Callback, tüketiciye en çok 1.024 kayıt tutan bir kuyruk üzerinden veri verir. ETW kayıp sayaçları ve yerel kayıp sayısı değiştiğinde tam süreç listesi yenilenir. Taramadan önceki gecikmiş olaylar elenir, taramayla örtüşen olaylar PID ve oluşturulma zamanı üzerinden idempotent işlenir. [ETW tüketici API’si](https://learn.microsoft.com/en-us/windows/win32/api/evntrace/nf-evntrace-opentracefromrealtimelogger)
- `process-sample` istek üzerine `NtQuerySystemInformation(SystemProcessInformation)` ile iki süreç listesi okur. Platform süreçlere tek tek tutamaç açmadan PID, oluşturulma zamanı, ad, kullanıcı/çekirdek CPU süresi ve G/Ç baytlarını alır. Core iki listede PID ve oluşturulma zamanı eşleşen kayıtların farkını alır. Yüzdenin paydası monotonik ölçüm penceresidir ve bir mantıksal işlemcinin kapasitesini temsil eder. Son listedeki yeni kimlikler `no-baseline`, gerileyen sayaçlar `invalid-delta` ile raporlanır. [Windows süreç listesi](https://learn.microsoft.com/en-us/windows/win32/api/winternl/nf-winternl-ntquerysysteminformation)
- CPU meşguliyeti iki `GetSystemTimes` okumasının farkından hesaplanır. Payda Δkernel + Δuser, pay payda − Δidle değeridir. Birden çok işlemci grubu durum kodu ve `null` üretir. [GetSystemTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes)
- `Stopwatch` aralık süresini, UTC kaydın anını verir. Bellek bayt, pil doluluğu yüzde, pil deşarj hızı mW cinsindendir. Bilinmeyen değer `null` ve durum koduyla raporlanır. [Bellek API'si](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex) · [Güç durumu](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-system_power_status)
- Güç bildirimi kayıt anında mevcut durum için de gelebilir. `wake=power-notification` tek başına fişin çekildiği anlamına gelmez. [Bildirim API'si](https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powersettingregisternotification)
- dGPU'yu uyandırabilecek her sorgu (NVAPI, `nvidia-smi`, DXGI adaptör sayımı, GPU motor sayaçları) eklenmeden önce PnP güç durumu üzerinden etkisi ölçülür. [Windows D3 alt durumları](https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/device-sleeping-states)

## Journal ve geri alma

Otomatik derleme kuralı, geçmiş için zaten alınan iki süreç listesini kullanır. Aynı pencerenin sınırlarında alınan `GetSystemTimes` farkı makine yükünü verir. Core giriş ve çıkış eşiklerini değerlendirir. Servis oturum bildirimleri, kullanıcı komutları ve ölçüm kararlarını sıralar. Aday seçiminden geçen işçilerde Platform, elle öncelik değişikliğinde kullanılan yol, oluşturulma zamanı ve koruma denetimlerini uygular. Kural yalnız işçinin önceliğini `Normal` değerinden `BelowNormal` değerine indirir ve bu değişikliği journal’a yazar. EcoQoS işçinin kendi ayarında kalır. Geçersiz pencere, hedefin kaybı veya düşük yük geri alma nedenidir. Servis açılırken önceki koşunun otomatik kayıtları, eski sürümden kalmış EcoQoS kayıtları dahil, geri alınır. Temiz duruşta da aynı kayıtlar kapatılır. Yönetici tercihi korumalı veri dizininde tutulur.

`process-lower-priority` isteği 4 bayt PID ve 8 bayt oluşturulma FILETIME değeri taşır. Servis yükseltilmiş istemcinin oturumunda güncel seçimi tekrar yapar. Platform, PID ile çekirdekten alınan tam yürütülebilir yolunu kurulu derleme araçlarının yollarıyla karşılaştırır. Eşleşme sonrasında açtığı sorgu tutamacında dosya yolunu, PID ve oluşturulma zamanını, kritik süreç bayrağını ve Windows koruma düzeyini denetler. Bu tutamacı journal işlemi boyunca açık tutar. Yalnız güvenli mod dışında, normal öncelikli işçide `BelowNormal` uygulanır. Yeniden denemede aynı etkin kayıt döner. [Windows süreç koruması](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocessinformation) · [Kritik süreç sorgusu](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-isprocesscritical)

Servis `process-settings` kayıtlarını açarken PID ve oluşturulma zamanını önce süreç listesinde, ardından kullanacağı Windows tutamacında doğrular. Kapanmış veya PID’si yeniden kullanılmış hedef Core’a sona ermiş olarak bildirilir. Aynı kimlik listede dururken erişim hatası alınırsa kayıt sonraki deneme için korunur. Okuma için sorgu ve eşzamanlama, geri yazım için ek olarak ayar değiştirme yetkisi istenir. [Kurtarma deneyi](HARDWARE.md#proc-02--süreç-journal-kurtarması--2026-12-03)

İşçi CPU tavanı AdaptiveOS’un oluşturduğu özel Job Object üzerinde tutulur. Üyelik süreç ömrü boyunca sürdüğünden işçi, işi ve alt süreçleri başlatmadan önce denetleyicinin komutunu bekler. Tavan journal üzerinden kaldırılabilir. Son job tutamacı kapanınca bu işçiler de sonlanır. Affinity yazımı tek işlemci gruplu cihazlarda, bu job’a üyeliği doğrulanan ve özel thread affinity politikası kullanmayan işçiler içindir. [Windows Job Object ömrü](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects) · [Windows affinity kapsamı](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setprocessaffinitymask)

Her eyleyici yazımının journal kaydı `id`, `module`, `target`, `original`, `applied`, `owner`, `utc` ve `state` alanlarını taşır. Hedef, tür ve kanonik kimlikten oluşur. Süreç hedefinde PID ve oluşturulma zamanı birlikte kullanılır. Durumlar `pending`, `applied`, `reverted`, `conflict` ve `failed`.

- **Kayıt düzeni.** Core'daki `ChangeJournal` sürümlü JSON'u aynı yerel dizinde bir geçici dosyaya yazar, diske boşaltır ve tek yeniden adlandırmayla yayınlar. Journal açıkken yanındaki `.lock` dosyası tek koordinatörü, koordinatörün kilidi de işlemlerin sırasını korur. Servis entegrasyonunda yerel journal dizinine SYSTEM ve yöneticiler yazabilir. Eyleyici her kaynak için karşılaştırılabilir bir değer döndürür ve `null` ile kaynak örneğinin sona erdiğini bildirir.
- **Uygulama.** `pending` kaydı kalıcı olduktan sonra özgün değer yeniden okunur. Kaynak başına tek etkin kayıt tutulur. Aynı sahibin eşleşen isteği ikinci yazım üretmez. Yeni bir değer için etkin sahiplik önce kapatılır.
- **Açılışta uzlaştırma.** Servis yeni işlem kabul etmeden `pending` ve `applied` kayıtları geri okur. Hedefte uygulanan değer varsa durum `applied`, özgün değer varsa veya hedef kapanmışsa `reverted`, başka değer varsa `conflict` olur.
- **Panik geri alma.** Agent kısayolu ve CLI komutu etkin kayıtları ters sırada işler. Güncel değer journal'ın uyguladığı değerle eşleşirse özgün değer yazılır ve geri okunur. Bir geri alma hata verirse diğer kayıtlar işlenir ve başarısız işlem tekrar denenebilir.
- **Kaldırma.** Kaldırıcı servisi durdurur, çevrimdışı geri almayı doğrular ve sonra SCM kaydını kaldırır. AdaptiveOS’a ait güç şemalarının kaldırılması güç motoru kartındadır.
- **Sürüklenme.** Windows Update veya kullanıcı bir debloat ayarını geri getirirse denetim bunu `drift` olarak raporlar. Yeniden uygulama profil ayarına bağlıdır.

Bugünkü `PlanSnapshot` bu journal'ın ilk kaydı gibi çalışır. Güç modülü yazıldığında aynı sözleşmeye taşınır.
