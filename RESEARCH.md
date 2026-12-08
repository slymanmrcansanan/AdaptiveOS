# Teknik referanslar ve kaynak kodu incelemesi

## Yüklü uygulamaları Windows’ta seçme · 2026-12-07

Programlar ve Özellikler klasöründeki her masaüstü kaydı kendi eylemlerini sunar. Explorer’ın etkileşimli masaüstü otomasyon nesnesi üzerinden seçili kaydın kaldırma eylemi çağrılabilir. `FolderItemVerb.DoIt` sonuç değeri döndürmediği için kaldırmanın tamamlanması ayrıca program kaydından okunur. [Windows Shell eylemi](https://learn.microsoft.com/en-us/windows/win32/shell/folderitemverb-doit) · [Explorer’ın masaüstü otomasyon nesnesi](https://devblogs.microsoft.com/oldnewthing/20131118-00/?p=2643)

Windows Shell, sanal klasördeki öğenin kimliğiyle üst klasörü açıp öğeyi seçebiliyor. Masaüstü programlarında Programlar ve Özellikler kaydı, paketli uygulamalarda Başlat menüsünün uygulama kimliği kullanılıyor. Acer’da aile kimliğiyle açılan Windows Ayarları bağlantısı genel uygulama listesini gösterdi. [Shell seçim işlevi](https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shopenfolderandselectitems) · [Ayarlar bağlantısı hakkında cihaz raporları](https://github.com/MicrosoftDocs/windows-dev-docs/issues/3688)

Doğrudan kaldırma kataloğuna eklenen üç uygulamanın yeniden kurulum bağlantıları Microsoft Store ürün sayfalarıyla karşılaştırıldı. [Hesap Makinesi](https://apps.microsoft.com/detail/9wzdncrfhvn5) · [Not Defteri](https://apps.microsoft.com/detail/9msmlrh6lzf3) · [Ekran Alıntısı Aracı](https://apps.microsoft.com/detail/9mz95kl8mr0l)

## Derleme sırasında pencere yanıtı · 2026-12-03

Karşılaştırmada iki gecikme ayrı ölçülür. Deney penceresinde süre, UI iş parçacığına çağrı gönderildiğinde başlar ve etiketin eşzamanlı çizimi tamamlandığında biter. İkinci ölçüm, ısınma sonrasında ön planda bulunan tek pencereye `WM_NULL` gönderir. Bu pencere ön plandan çıkınca örnek atlanır. 100 ms içinde yanıt alınamayan çağrılar ayrı sayılır. Bu ölçümler mesaj işleme ve test çiziminin süresini verir. Fiziksel girdiden ekranın yenilenmesine kadar geçen süre ayrı bir deney gerektirir. [WM_NULL](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-null) · [SendMessageTimeoutW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendmessagetimeoutw)

## Derleme işçisinin kimlik ve koruma denetimi · 2026-12-03

`SystemProcessIdInformation` sorgusunda çağıran PID’yi ve bir Unicode tamponunu verir. Böylece Platform, hedef sürece tutamaç açmadan önce çekirdeğin bildirdiği dosya yolunu süzebilir. Eşleşen işçinin sorgu tutamacında `QueryFullProcessImageNameW` yerel sistem yolu biçiminde tekrar okunur. `IsProcessCritical` ve `ProcessProtectionLevelInfo` ayrı özellikleri ölçer. Her iki sorgunun da başarılı olması, kritik bayrağın kapalı olması ve koruma düzeyinin `PROTECTION_LEVEL_NONE` olması gerekir. [phnt yapı tanımı](https://github.com/winsiderss/systeminformer/blob/master/phnt/include/ntexapi.h) · [Yürütülebilir dosya yolu](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew) · [Windows koruma düzeyi](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/ns-processthreadsapi-process_protection_level_information) · [Kritik süreç bayrağı](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-isprocesscritical)

## Süreç CPU ve G/Ç sayaçları · 2026-12-03

`SystemProcessInformation` tek okumada değişken uzunluklu süreç kayıtları döndürür. `NextEntryOffset` bir sonraki kaydı gösterir, son kayıtta sıfırdır. Microsoft bu iç API’nin ileride değişebileceğini belirtiyor. Platform’un kullandığı alan düzeni için phnt başvurusu ve Acer’daki bağımsız sayaç testi birlikte kullanıldı. [Microsoft API belgesi](https://learn.microsoft.com/en-us/windows/win32/api/winternl/nf-winternl-ntquerysysteminformation) · [phnt alan düzeni](https://ntdoc.m417z.com/system_process_information) · [Acer ölçümü](HARDWARE.md#proc-01--süreç-ölçümü--2026-12-03)

Süreç G/Ç sayaçları dosya, ağ ve aygıt işlemlerini toplar. Bu yüzden CLI alanları `ioReadBytes` ve `ioWriteBytes` adlarını taşır. Fiziksel diske özgü kullanım için ayrı ölçüm gerekir. [Windows süreç sayaçları](https://learn.microsoft.com/en-us/previous-versions/aa394323(v=vs.85))

## Referans projeler ve özellik matrisi · 2026-12-03

Lisanslar [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) içindeki revizyonlardan, eksik olanlar proje sayfalarından alınmıştır. "Doğrulanacak" işaretli satırların kök lisans dosyası revizyonuyla kaydedilmesi gerekir. Proje GPL-3.0-or-later olduğu için GPL, LGPL, MIT ve MPL projelerinden kod, başlıkları korunarak alınabilir. Tabloda "davranış" yazan GPL projeleri artık kod kaynağı olarak da kullanılabilir. Tescilli projeler yalnız davranış referansıdır.

| Proje | Lisans | AdaptiveOS'a kattığı yetenek | Yeniden kullanım | Bu cihazdaki sınır |
|---|---|---|---|---|
| Process Lasso | Tescilli | ProBalance (geçici öncelik düşürme), kalıcı öncelik/affinity kuralları, CPU Sets, güç profili otomasyonu, oyun modu | Yalnız davranış | Ryzen 5500U'da P/E çekirdek yok, CPU Sets faydası CCX yerelliğiyle sınırlı |
| Winderust | GPL-3.0 | Windows ayar/optimizasyon derlemesi; kaynak incelemesi bekliyor | Kod kopyalama yok, davranış | — |
| RyzenAdj | LGPL-3.0 | SMU mailbox ile STAPM, fast/slow PPT, Tctl, akım limitleri; aile bazlı mesaj kimlikleri | DLL olarak dinamik bağlama mümkün, fakat Windows'ta WinRing0 taşıdığı için kullanılmaz. Mesaj kimlikleri belgelenmiş arayüz olarak referans | Lucienne (5500U) desteklenen aile. BIOS'un limitleri sıfırlaması yeniden uygulama gerektirebilir |
| UXTU | GPL-3.0 | RyzenAdj üstüne profil, oyun algılama, otomatik TDP | Davranış | Aynı sürücü sorunu |
| G-Helper | GPL-3.0 | ASUS ATKACPI IOCTL'leri, model soyutlaması, GPU modu, ekran yenileme hızı otomasyonu | Model/sağlayıcı ayrımı mimarisi | ASUS'a özel aygıt, Acer'a taşınmaz |
| NoteBook FanControl (NBFC) | GPL-3.0 | Model başına EC register haritası, sıcaklık–fan eğrisi | Config biçimi ve eğri mantığı davranış olarak. A715-42G config'i bulunamadı | EC haritası cihazda okunarak çıkarılmalı |
| LibreHardwareMonitor | MPL-2.0 | AMD Family 17h SMN sıcaklık okuma, PawnIO erişim katmanı, sensör modeli | Dosya düzeyinde copyleft: kütüphane olarak değiştirmeden kullanılabilir | PawnIO kurulumu gerekir |
| Fan Control | Tescilli | Eğri, karma ve tetikleyici tabanlı fan mantığı, eklenti sistemi | Yalnız davranış | Acer EC desteği belirsiz |
| Win11Debloat | MIT | AppX listesi, kayıt ayarları (regfiles), geri alma regfile'ları | Listeler ve regfile'lar bildirimle kullanılabilir. Önceki işlemlerin denetimi bu listelerle yapılır | — |
| WinUtil | MIT | Tweak kataloğu (JSON), servis profilleri, winget kurulumları | Katalog bildirimle kullanılabilir | — |
| Sophia Script | MIT | Çok sayıda belgelenmiş ve geri alınabilir ayar fonksiyonu | Ayar tanımları bildirimle kullanılabilir | — |
| AtlasOS | GPL-3.0 (doğrulanacak) | Playbook ile derin servis/bileşen kaldırma | Davranış. Update ve Defender'ı etkileyen adımlar [SAFETY.md](SAFETY.md) gereği dışarıda | — |
| System Informer | MIT | `phnt` NT yapı tanımları, süreç/servis/ağ gözlemi, I/O ve bellek önceliği | `phnt` tanımları bildirimle kullanılabilir | Çekirdek sürücüsü (KSystemInformer) kullanılmaz |
| Autoruns | Sysinternals tescilli | Tüm otomatik başlatma noktalarının kataloğu | Konum listesi davranış olarak | — |
| PowerToys | MIT | FancyZones pencere düzeni, Awake, kısayol yöneticisi | Kod bildirimle kullanılabilir | — |

### AdaptiveOS'taki karşılıkları ve eksikler

| Yetenek | Referans | AdaptiveOS bugün | Hedef modül | Öncelik |
|---|---|---|---|---|
| Journal ve tam geri alma | Hiçbiri bütünleşik değil | Plan GUID snapshot'ı | CORE | 1 |
| Ön plan algılama, süreç kuralları, ProBalance | Process Lasso | Yok | PROC + Agent | 1 |
| EcoQoS, G/Ç ve bellek önceliği | Process Lasso, System Informer | Yok | PROC | 1 |
| Güç şeması, boost, EPP, AC/DC | UXTU, G-Helper, Process Lasso | Etkin planı okuma | PWR | 1 |
| Pil deşarj hızıyla enerji ölçümü | — | Yok | SENS | 1 |
| Senaryo sınıflandırma ve durum makinesi | UXTU (oyun), Process Lasso (profil) | Yalnız örnekleme aralığında histerezis | Core | 2 |
| Debloat denetimi ve kullanım kanıtı | Win11Debloat, WinUtil, Sophia, Autoruns | Yok | DBL | 2 |
| Debloat uygulama ve geri yükleme | Aynı | Yok | DBL | 2 |
| SMU limitleri ve CPU sıcaklığı | RyzenAdj, UXTU, LHM | Yok | SMU | 3 |
| Uygulama başına GPU, dGPU bekçisi | G-Helper | Kayıtlı sürücü envanteri | GPU | 3 |
| Fan okuma ve kontrol | NBFC, Fan Control | WMI şeması ve örnek erişimi | FAN | 4 |
| Animasyon, Explorer, başlangıç | Sophia, WinUtil, Autoruns | Yok | UX / DBL | 3 |
| Pencere ve sanal masaüstü | PowerToys | Yok | UX | 4 |

### Win11'de yapılabilirlik

- **Süreç yönetimi** kullanıcı kipi API'leriyle tam yapılabilir. Korumalı süreçlere (PPL, anti-cheat) yazılamaz. EcoQoS hibrit olmayan Ryzen'de frekansı düşürerek etki eder, etkisi pilde mW ile ölçülür.
- **5500U topolojisi:** 6 çekirdek iki CCX'e bölünmüştür ve her CCX'in kendi L3'ü vardır. Oyunu tek CCX'e, arka planı diğerine yerleştirme cihazda ölçülecek bir hipotezdir.
- **Güç şeması kolları** sürücüsüz ve anında geri alınabilir. Boost'u kapatmak ve en yüksek işlemci durumunu sınırlamak, fan sesini ısı kaynağından azaltan en düşük riskli yoldur. EPP'nin bu CPU'da CPPC ile etkili olup olmadığı ölçülecek.
- **SMU** yalnız çekirdek erişimiyle yapılır. PawnIO'nun bir RyzenSMU modülü var. HVCI açıkken yüklenip yüklenmediği cihazda sınanacak. [nwinfo PawnIO modülleri](https://deepwiki.com/a1ive/nwinfo/6.2-kernel-drivers-and-low-level-hardware-access)
- **CPU sıcaklığı** Windows'ta sürücüsüz okunamıyor. Bu cihazda ACPI termal bölgesi desteklenmiyor.
- **Fan:** `AcerGamingFunction` Aspire serisinde NitroSense olmadan bulunuyor, metodların gerçekten çalıştığı kanıtlanmadı. NBFC'de bu model için config bulunamadı, Arch Wiki Nitro AN515-43 config'ini yakın Acer modelleri için anıyor. [Arch Wiki Acer](https://wiki.archlinux.org/title/Laptop/Acer)
- **dGPU:** GTX 1650 mobilin güç limiti değiştirilemez. Harici monitör dGPU'ya bağlı bir porttaysa GPU uyanık kalır.
- **Debloat kullanım kanıtı:** SRUM veritabanı (`%SystemRoot%\System32\sru\SRUDB.dat`, 30–60 günlük uygulama kaynak kullanımı), BAM kayıtları, Prefetch ve Task Scheduler geçmişi yönetici yetkisiyle okunabilir.
- **Sanal masaüstü:** Belgelenmiş `IVirtualDesktopManager` yalnız pencereyi masaüstüne taşır. Oluşturma ve geçiş belgelenmemiş COM arayüzleri ister ve Insider build'lerde değişir.
- **Windows Update** özellik güncellemelerinde kaldırılan uygulamaları ve servis ayarlarını geri getirebilir. Debloat modülü sürüklenmeyi denetlemelidir.


## Başlangıç iddialarının denetimi · 2026-12-02

İlk envanter dokuz Markdown belgesinden oluşuyordu. Önceden hazırlanmış AdaptiveOS uygulaması veya test takımı bulunmuyordu.

| İncelenen iddia | Kaynaktan çıkarılabilen sonuç ve proje kararı |
|---|---|
| Acer WMI şeması fan profili veya RPM desteği gösterir | Linux acer-wmi kaynağı model eşlemesi ve aileye özgü sensör çözümlemesi içeriyor. Bir Windows MOF tanımı Aspire BIOS'unda aynı semantiği kanıtlamaz. Bu cihazda yalnız örnek erişimi sınandı. [acer-wmi kaynağı](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c) |
| G-Helper erişimi Acer'a taşınabilir | Kaynak ASUS ATKACPI aygıtını açıyor ve aygıta özel IOCTL gönderiyor. Model bilgisini uygulamanın geri kalanından ayırma fikri kullanılabilir. [AsusACPI.cs](https://github.com/seerge/g-helper/blob/f4b1435fecdee4b6bf4e9c0efa1d25944a8237b6/app/AsusACPI.cs) |
| RyzenAdj ve LibreHardwareMonitor doğrudan güvenli sensör sağlar | İncelenen RyzenAdj ağacı Windows için WinRing0 DLL/SYS dosyaları içeriyor. LibreHardwareMonitor'da PawnIO erişim kodu var. Bu bulgular hedef makinede güvenlik, HVCI, sensör birimleri veya model desteği sağlamaz. İki proje de prototipe alınmadı. [RyzenAdj Windows dosyaları](https://github.com/FlyGoat/RyzenAdj/tree/44438e1ba2bd5882b7ce68b6d2cfae9599fcf2b8/win32) · [PawnIo.cs](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/9e2d677cefff5c614ecc38da88fbc447eb478e2a/LibreHardwareMonitorLib/PawnIo/PawnIo.cs) |
| ProBalance yaklaşımı akıcılığı veya sessizliği garanti eder | Bitsum belirli arka plan süreçlerinin önceliğini geçici azaltmayı açıklıyor. Burada akıcılık, watt veya ses kazanımı için kontrollü karşılaştırma gerekir. [Bitsum ürün açıklaması](https://bitsum.com/how-probalance-works/) |
| PDH veya DXGI ile D3cold kesin belirlenebilir | Windows D3hot ve D3cold'u ayrı tanımlar. Motor kullanım sayacı ve kayıtlı aygıt kimliği fiziksel beslemeyi ölçmez. CLI bu alanı ölçülmemiş olarak bildirir. [Windows güç durumları](https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/device-sleeping-states) |
| Sistem çapında Git ve birden fazla native araç zinciri gerekir | Oturumun PATH'inde Git çalıştı. Resmi SDK arşivi ve yayın SHA-512 değeri doğrulanarak proje içine .NET kuruldu. Harici paket ve sürücü gerekmedi. [Microsoft 10.0 yayın verisi](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json) |

Mevcut servis durumu veya bir kayıt değeri, o değeri Win11Debloat'un yazdığını ispatlamaz. Geçmiş kullanım kullanıcı beyanıdır. Fanın boşta neden açıldığı, gerçek AC/DC geçiş gecikmesi ve GPU uyanmasının kaynağını belirleme açık deneylerdir. Lisans kanıtları [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) ve kullanılan Win32 işlevleri [ARCHITECTURE.md](ARCHITECTURE.md) içinde kayıtlıdır.
