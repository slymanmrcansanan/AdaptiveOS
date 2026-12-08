# Referans makine ve ölçüm kayıtları

## Envanter · 2026-12-02

| Alan | Bağımsız gözlem | Kaynak |
|---|---|---|
| Model ve firmware | Acer Aspire A715-42G, Insyde V1.11. BIOS sağlayıcısının bildirdiği tarih 22.06.2026. | Win32_ComputerSystem, Win32_BIOS, CLI registry envanteri |
| CPU | AMD Ryzen 5 5500U with Radeon Graphics, 6 çekirdek / 12 mantıksal işlemci | Win32_Processor ve CLI envanteri |
| Fiziksel bellek | 33.649.389.568 bayt, yaklaşık 31,34 GiB işletim sistemine görünür bellek | Win32_ComputerSystem, GlobalMemoryStatusEx ve Win32_OperatingSystem |
| Kayıtlı ekran bağdaştırıcıları | Radeon Graphics 1002:164C, 27.20.14032.15001. GeForce GTX 1650 10DE:1F9D, 32.0.15.9579. Her ikisinde alt sistem 15241025. | Enum/PCI anahtarları ve Display sınıfının sürücü kayıtları. GPU oturumu açılmadı. |
| Windows | Windows 11 Pro build 26300. Win32_DeviceGuard VBS durumu 2, SecurityServicesRunning alanı {0}. Bu ölçümden HVCI etkinliği çıkarılmadı. | Win32_OperatingSystem, Win32_DeviceGuard |
| Güç | Etkin Aspire - Gunluk, `30e93741-37a3-4abc-9ea9-150043a71d72`. Dengeli planı da listede. AP18C4K pil. CLI örneğinde priz bağlı, %100. | PowerGetActiveScheme, powercfg /list, Win32_Battery, GetSystemPowerStatus |
| Servisler | AMD External Events Utility ve NVDisplay.ContainerLocalSystem çalışıyordu. Acer/NitroSense/Quick Access ad kalıplarına uyan servis çıkmadı. Bu tarama bütün OEM yazılımlarının envanteri değildir. | Get-Service |
| Araçlar | Oturumda Git 2.56.0.windows.4, winget 1.29.380. Sistem .NET x64 host/runtime 10.0.13 ve başlangıçta SDK yoktu. Projeye özel SDK 10.0.404, bu SDK'nın taşıdığı runtime 10.0.15. | git --version, winget --version, iki dotnet hostu |
| NVIDIA aracı | System32 içinde nvidia-smi.exe kayıtlı. Yalnız dosyanın varlığı kontrol edildi. | Dosya envanteri |

## Donanıma bağlı sınırlar · 2026-12-03

Bu bölüm kaynaklardan ve ürün belgelerinden çıkarılmıştır. Her satır cihazda ilgili kartla doğrulanacaktır.

| Konu | Beklenen durum | Doğrulama kartı |
|---|---|---|
| CPU topolojisi | 5500U'da hibrit çekirdek yok. 6 çekirdek iki CCX'e bölünmüş, her CCX'in kendi L3'ü var. `GetLogicalProcessorInformationEx` ile önbellek grupları okunacak. | PROC-02 |
| EPP / CPPC | Windows'un EPP ayarının bu CPU'da frekansa etkisi bilinmiyor. | PWR-01 |
| CPU sıcaklığı | ACPI termal bölgesi CIM 7 döndürüyor. Sürücüsüz okuma yolu yok. PawnIO AMD SMN okuması adayı. | HW-01 |
| SMU limitleri | Lucienne RyzenAdj'ın desteklediği aile. BIOS'un limitleri ne sıklıkla sıfırladığı bilinmiyor. | HW-02 |
| dGPU | GTX 1650 mobilin güç limiti değiştirilemez. Harici görüntü çıkışının hangi GPU'ya bağlı olduğu ölçülmedi. | HW-03 |
| Fan | `AcerGamingFunction` metodlarının bu BIOS'ta sonuç üretip üretmediği bilinmiyor. NBFC'de bu model için config bulunamadı. | FAN-01 |

## Yeteneklerin yetkiye göre sınanması

Normal ve UAC ile yükseltilmiş belirteç ayrı ayrı doğrulandı. Standart kullanıcı testi [Probe-Capabilities.ps1](tools/Probe-Capabilities.ps1) ile tekrarlanabilir. Yönetici testinde yalnızca iki sınıfta süre sınırlandırılmış örnek okuması yapıldı.

| root/wmi sınıfı | Şema | Standart kullanıcı | Yönetici |
|---|---|---|---|
| AcerGamingFunction | Active, InstanceName ve 25 metod | Örnek erişimi reddedildi, CIM 2 | En az bir örnek okunabildi. Fan/profil metodu çağrılmadı. |
| MSAcpi_ThermalZoneTemperature | Şema var | Not supported, CIM 7 | Aynı sonuç, CIM 7 |
| AcerBiosConfigurationTool | 3 metod | Şema okundu | Denenmedi |
| KernelThermalPolicyChange | Olay şeması mevcut | Şema okundu | Olay teslimi denenmedi |
| KernelThermalConstraintChange | Olay şeması mevcut | Şema okundu | Olay teslimi denenmedi |

`GetGamingFanSpeed`, `GetGamingProfile` ve `GetGamingSysInfo` şemalarında `gmInput UInt32` ve `gmOutput UInt64` görüldü. Bunların cihazda hangi girdiyle hangi birimde sonuç ürettiği bilinmiyor. Önceki oturumun bildirdiği örnek adı `ACPI\PNP0C14\APGe_0`; bu turdaki yükseltilmiş sınama yalnız örnek varlığını ölçtü. Fan RPM ve CPU sıcaklığı açık kalır.

Windows'un Türkçe İşlemci ve İşlemci Bilgileri sayaç kümeleri listelendi. Microsoft-Windows-Kernel-Power sağlayıcı metadatası erişilebilirdi. GPU iz oturumu başlatılmadı. ETW olay içeriği, D3cold ve uyanan süreç doğrulanmadı.

## Release kabul ölçümleri

### DBL-03 · Kaldırma penceresi doğrulaması · 2026-12-08

Release çıktısı, Windows masaüstünde ayrı bir geçici dizinde yapay uygulama kayıtlarıyla çalıştırıldı. UI Automation, korumalı satırın açıklamasını ve kapalı düğmesini, uygun programın seçimini ve onayını kontrol etti. Sihirbaz açıkken veya envanter okunamazken başarı bildirilmedi. Kaydın kaybolduğu sonraki okumada aynı pencere kaldırmayı doğruladı ve yenilemeden sonra yeniden kurulum kaynağını göstermeyi sürdürdü. [Pencere testi](tests/Test-InstalledAppsWindow.ps1)

Sol çift tıklama olayı ayrı bir tepsi örneğinde yüklü uygulamaları açtı, küçültülen aynı pencereyi geri getirdi ve kapatılan pencereyi yeniden açtı. Acer’daki salt okunur envanter 183 kayıt döndürdü. Bu okumada 66 kayıt kaldırılabilirdi ve kalan 117 kaydın her birinde kaldırmayı engelleyen bir neden vardı. Bütün envanter kaynakları okunabildi.

Kurulu tepsi görevindeki Agent güncellendi. Kurulu dosyaların SHA-256 değerleri Release paketiyle eşleşti. Windows bildirim alanındaki AdaptiveOS simgesine sol çift tıklanınca yeni Agent sürecinde `AdaptiveOS · Yüklü uygulamalar` penceresi açıldı. Güncelleme sonunda görev ve servis `Running` durumundaydı.

<a id="dbl-acer-desktop-remove"></a>

### DBL-03 · Masaüstü kaldırıcısını uygulamadan başlatma · 2026-12-07

Acer’ın 65 masaüstü kaydından 57’si kaldırma filtresine girdi. Yedi kayıt koruma listesiyle eşleşti. Microsoft Edge yalnız Değiştir sundu. Dokuz uygun AppX uygulamasıyla birlikte doğrudan seçim toplamı 66 oldu. Kısayolun açtığı Release penceresinde UI Automation aynı 66 kaydı gördü. Git işaretlendiğinde Seçilenleri kaldır düğmesi etkinleşti, işaret kaldırılınca kapandı.

Standart kullanıcı oturumunda benzersiz bir geçici program kaydı oluşturuldu. Üretim kodu Explorer’ın o kayda verdiği kaldırma eylemini çağırdı. İlk yanıt `submitted` oldu. Test ardından hem kullanıcı kayıt defterinde hem Explorer listesinde kaydın silindiğini okudu. Aynı kayıt tekrar kuruldu ve Explorer’dan aynı kimlikle geri okundu. Deney geçici bir günlük kullandı. UAC ve sistem geri yükleme noktası bu cihaz deneyinin dışında kaldı. Release derlemesi, Core 58/58, Windows 18/18 ve AppX/masaüstü yapay kaldırma testleri geçti. [Cihaz deneyi](tests/Test-DesktopRemoval.ps1) · [Regresyonlar](tests/Test-Debloat.ps1)

<a id="dbl-acer-installed-apps"></a>

### DBL-01 ve DBL-03 · Yüklü uygulamalar ekranı · 2026-12-07

Acer’da standart kullanıcıyla açılan yerel Release ekranında 65 masaüstü programı ve 22 paketli uygulama ana listede toplam 87 kayıt verdi. Ayrı filtrede 98 diğer paket ve bileşen vardı. Doğrudan kaldırma filtresinde dokuz Store uygulaması listelendi. Masaüstü sayısı Windows’un Programlar ve Özellikler klasöründeki 65 kayıtla eşleşti.

UI Automation beş filtrenin sayaçlarını, AutoHotkey aramasında tek sonucu, eşleşmesiz aramanın boş durumunu ve başlangıçta kaldırma düğmesinin kapalı olduğunu doğruladı. Son Release penceresinden Git ve Monitorian açıldı. Windows’un bildirdiği seçili öğeler Programlar ve Özellikler’de Git, Uygulamalar klasöründe Monitorian idi. İki öğenin bağlam menüsünde Kaldır komutu görüldü. Release derlemesi 0 uyarı ve 0 hatayla bitti. Core 58/58, Windows 18/18 ve yapay AppX kaldırma testi geçti. Canlı kaldırma ve yeniden kurulum çevrimi açık.

<a id="dbl-acer-appx"></a>

### DBL-01 ve DBL-03 · Hesap bazında AppX denetimi · 2026-12-04

Acer’daki kullanıcının güncel kayıtlarında 12 ailelik isteğe bağlı uygulama kataloğundan altısı bulundu. Yardım Al, Telefon Bağlantısı, Kamera, Fotoğraflar, Medya Oynatıcı ve Paint için hem ana paket hem paket demeti vardı. Altı demetin tamamı Store imzalıydı ve kaldırma önizlemesinde her uygulama tek satır olarak gösterildi. Ürün kimliği ile paket ailesi Microsoft Türkiye Store kataloğunda karşılaştırıldı. Liste kullanım sıklığı ölçümü içermez.

Release penceresi gerçek masaüstünde açıldı. UI Automation altı işaretsiz satır gördü. Tek kutuyu işaretlemek kaldırma düğmesini etkinleştirdi, işareti silmek tekrar kapattı. Denetim sırasında yüklü uygulama kaldırılmadı. Ayrı testte bellek içi paketler üzerinde paket koruması, bağımlılık, sürüm değişimi, geri yükleme noktası hatası, işlem öncesi kalıcı kayıt, kısmi hata, tekrar deneme ve yeniden kurulumun algılanması sınandı. Standart proje koşusunda Release 0 uyarı ve 0 hata, Core 58/58, Windows 18/18 ve AppX testi geçti. Canlı Store kaldırma ve yeniden kurulum çevrimi açık. Kurulu Agent güncellemesi için UAC iptal edildi. Pencere yerel Release çıktısından standart kullanıcıyla açıldı, kurulu servis ve Agent çalışmayı sürdürdü. [Test](tests/Test-Debloat.ps1)

<a id="proc-03-adaptiveos-video"></a>

### PROC-03 · AdaptiveOS derlemesi sırasında video · 2026-12-04

Acer Aspire A715-42G’de 02:14–02:15 (UTC+3) arasında `fd4611d` tabanlı çalışma ağacı ve projeye özel SDK 10.0.404 kullanıldı. Yerel restore ve ısınma derlemesinden sonra `.\.tools\dotnet\dotnet.exe build AdaptiveOS.sln -c Release --no-restore --no-incremental` sekiz kez çalıştırıldı. Her koşuda çözümün yedi projesi yeniden derlendi. Sıra kapalı, açık, açık, kapalı, açık, kapalı, kapalı, açıktı. Cihaz prizde, etkin plan Aspire - Gunluk idi.

Edge ön planda aynı yerel 1920 × 1080, 24 kare/sn Sintel fragmanını sessiz oynattı. Her derleme videonun 8. saniyesinde başladı. Kareler derleme başlangıcı ile süreç çıkışı arasındaki ilk ve son tarayıcı okumalarından hesaplandı. Sayacın kapsamadığı en uzun bölüm başlangıçta 38 ms, bitişte 31 ms idi. Sekiz koşuda da video görünür ve odaktaydı, derleme arka planda kaldı. [Blender fragmanının kaynağı](https://googlechrome.github.io/samples/media-session/video.html) · [Tarayıcı kare sayacı](https://developer.mozilla.org/en-US/docs/Web/API/HTMLVideoElement/getVideoPlaybackQuality)

| Kural | Dört derleme (s), koşul içi sırayla | Ortalama | Düşen / toplam kare | Oynatma sırasında bekleme olayı |
|---|---|---:|---:|---:|
| Kapalı | 3,082 · 2,926 · 2,662 · 2,673 | 2,836 s | 0 / 268 | 0 |
| Açık | 2,914 · 2,761 · 2,840 · 2,588 | 2,776 s | 0 / 261 | 0 |

Windows örneklerinde yerel `dotnet.exe` ve `Roslyn\bincore\VBCSCompiler.exe` hep `Normal` öncelikteydi. Servisten derleme sırasında 27 kapalı ve 26 açık durum okundu. Hepsinde yönetilen işçi sayısı sıfırdı. Otomatik kurala ait kalıcı journal kayıt sayısı sekiz olarak kaldı. Her koşu kuralın yaklaşık 15 saniyelik ölçüm penceresinden kısa sürdü. Servisin açık koşularda bildirdiği sistem CPU örnekleri de %75 giriş eşiğinin altındaydı. Projenin yerel derleyici yolu ayrıca [yazıma uygun kurulum yollarının](src/AdaptiveOS.Platform/BuildWorkerPriority.cs) dışında kalıyor.

Bu iş yükünde kural müdahale etmedi. Ortalama süreler arasındaki 60 ms fark otomatik kısmaya bağlanamaz. İki kipte de kare sunumları arasındaki en uzun gözlenen aralık 51 ms idi. Servisin başlangıç tercihi açık olarak geri okundu, yönetilen işçi sayısı sıfırdı. Ham çıktı bu cihazda `artifacts/video-build-20261204/run-20261204-021426/results.json` konumunda tutuldu.

### Kurulu servis ve tepsinin kaynak kullanımı · 2026-12-04

Acer’da 02:03–02:04 (UTC+3) arasında, prizde ve kullanıcı oturumu açıkken `Win32_PerfRawData_PerfProc_Process` sayaçları iki kez okundu. Servisin PID’si SCM’den, Agent’ınki çalışan süreçten alındı. İki okumada da süreç kimliği ve başlangıç sayacı eşleşti. Sayaç penceresi 45,144 saniyeydi. Hemen önceki `service-status` örneğinde sistem CPU’su %31,56, etkin journal kaydı ve çakışma sayısı sıfırdı. Kısma tercihinin sorgusu standart kullanıcıya `access-denied` döndürdü.

| Süreç | Pencere boyunca CPU süresi | Tek mantıksal CPU payı | Pencere sonunda çalışma kümesi |
|---|---:|---:|---:|
| AdaptiveOS servisi (PID 22860) | 15,625 ms | %0,035 | 44,1 MiB |
| AdaptiveOS.Agent (PID 8644) | 0 ms | %0,000 | 35,6 MiB |

Bu tek pencere kurulu süreçlerin o andaki maliyetini gösterir. Faz 3’ün boşta CPU hedefi ve günlük kullanımda pil veya akıcılık etkisi ayrı ölçüm gerektirir.

### PROC-03 · Yalnız öncelikle derleme kısma · 2026-12-03

Acer Aspire A715-42G’de 17:21–17:28 (UTC+3) arasında kurulu LocalSystem servisiyle önceki [EcoQoS deneyinin](#proc-03--otomatik-derleme-kısma--2026-12-03) açık/kapalı karşılaştırması tekrarlandı. Bu sürüm, işçinin yalnız öncelik sınıfını düşürdü. Yük eşikleri, MSBuild projesi, 49.152 varlık, 24 parça, ısınma koşusu ve bitişten sonraki 35 saniyelik bekleme önceki deneyle aynıydı. Her koşu prizde ve aynı güç planında başladı. Üretilen kaynağın SHA-256 değeri dört koşuda da önceki deneyle eşleşti.

| Sıra | Otomatik kısma | Derleme (s) | Ön plan mesajı p95 (ms) | Pencere çağrı + çizim p95 (ms) | Ön plan örneği |
|---|---|---:|---:|---:|---:|
| A1 | Kapalı | 75,633 | 0,361 | 2,439 | 1.399 |
| B1 | Açık | 71,218 | 0,130 | 1,658 | 1.289 |
| B2 | Açık | 70,790 | 0,137 | 1,845 | 1.406 |
| A2 | Kapalı | 75,573 | 1,144 | 2,462 | 1.338 |

İki kapalı koşunun ortalama derlemesi 75,603 s, iki açık koşununki 71,004 s oldu. Açıkken 4,599 s (%6,1) daha kısa sürdü. Önceki EcoQoS ve öncelik deneyinin kendi kapalı koşularına göre farkı +19,243 s (%27,8) idi. Yeni seride koşu p95’lerinin ortalaması ön plan mesajında 0,7525 → 0,1335 ms, deney penceresinin çiziminde 2,4505 → 1,7515 ms oldu. Ön planda sabitlenen pencere 5.432 çağrının tümüne yanıt verdi. Kapalı koşulardaki ön plan gecikmesi 0,361 ve 1,144 ms arasında değişti. İki tekrar ve bu değişkenlik günlük kullanımdaki kazancın büyüklüğünü belirlemeye yetmiyor.

Windows’tan alınan 1.496 işçi örneğinin tümünde EcoQoS `automatic` idi. Açık koşularda `Normal → BelowNormal` ilk kez B1’de 28,126 s ve B2’de 25,502 s sonra görüldü. İşçi hâlâ hayattayken derleme bitiminden 17,093 s ve 14,699 s sonra öncelik yeniden `Normal` oldu. Kapalı koşuların her okumasında öncelik `Normal` idi. Deney sonunda kısma açık, etkin işçi, etkin journal kaydı ve çakışma sayısı sıfırdı. Release derlemesi 0 uyarı ve 0 hata verdi. Core 58/58 ve Windows 18/18 geçti. Windows testi, işçinin dışarıdan seçilen yüksek QoS değerini koruduğunu ve geri almanın yalnız önceliğe uygulandığını da doğruladı.

Yerel ölçümler `artifacts/proc-03-566083809b204fd79d9f13553b8cc561/results.json` ve aynı dizindeki dört `trial.json` dosyasında. Kurulu sürümün SHA-256 değerleri ve son servis durumu `artifacts/proc-03-priority-only-20261203-172106.txt` içinde. [Karşılaştırma betiği](tools/Compare-BuildThrottle.ps1) · [Ölçüm yöntemi](RESEARCH.md#derleme-sırasında-pencere-yanıtı--2026-12-03)

### PROC-03 · Otomatik derleme kısma · 2026-12-03

`fd4611d` tabanlı çalışma ağacında kurulu servis ve tepsi, veri dizini korunarak güncellendi. Oturum 5’te servis PID 13340 ve Agent PID 28196 olarak gözlendi. Release 0 uyarı ve 0 hata, Core 58/58 ve Windows 18/18. Pencerenin ön plana geçmesi, yükün düşmesi, kipin kapatılması ve işçinin açıkça yüksek QoS istemesi için geri alma testleri geçti. Standart CLI istemcisinin yönetim durumu sorgusu `access-denied` döndürdü.

16:40’taki uzun koşuda standart kullanıcı kendi sistem MSBuild işçisini başlattı. Sabit girdiden 49.152 varlığın özeti üretildi ve C# kitaplığı derlendi. İşçi PID 12280, derleme süresi 87,711 s, işçi CPU süresi 918,125 s. Aynı canlı süreçte Windows’tan okunan değerler şöyleydi.

| Başlangıçtan sonra | Öncelik | EcoQoS |
|---:|---|---|
| 0,054 s | Normal | Otomatik |
| 17,914 s | BelowNormal | Eco |
| 107,894 s | Normal | Otomatik |

Geri alma derleme bitiminden 20,183 s sonra, işçi hâlâ hayattayken gözlendi. Son servis sorgusunda etkin journal kaydı ve çakışma sıfırdı. Deney penceresi kontrol edilen 311 anın tamamında ön plandaydı. 1.733 örnekte UI çağrısı ve etiket çiziminin p95’i 4,170 ms, aynı ön plan penceresinin mesaj yanıtının p95’i 0,258 ms idi. Yerel ham kayıt `artifacts/proc-03-74b0a3720f2a459c8020c59915a78543/observe/trial.json`.

İlk kısa deneyde aynı üretilen kaynakla kapalı koşu 4,680 s, açık koşu 4,711 s sürdü. İki koşuda da Windows özgün ayarları gösterdi. İş, 15 saniyelik müdahale penceresinden önce bitti.

**Uzun yükün açık/kapalı karşılaştırması.** 16:46–16:54 (UTC+3) arasında her koşu 49.152 varlığı 24 parçayla işleyip C# kitaplığına derledi. Dört üretilen kaynak dosyasının SHA-256 değeri `3906D3B86B648E6104E75C7F8A50CE97A0EDD19A465BD94810E7A8CE3BDF1235` idi. Dört koşunun başında priz bağlı ve plan `30e93741-37a3-4abc-9ea9-150043a71d72` idi. Süre, MSBuild başlatılmasından derleme bitiş işaretinin görülmesine kadardır. Sonraki 35 s bekleme hariçtir.

| Sıra | Kip | Derleme (s) | Ön plan mesajı p95 (ms) | Deney penceresi çağrı + çizim p95 (ms) | Örnek |
|---|---|---:|---:|---:|---:|
| A1 | Kapalı | 68,705 | 0,190 | 1,692 | 1.300 |
| B1 | Açık | 87,611 | 0,156 | 1,654 | 1.717 |
| B2 | Açık | 89,422 | 0,148 | 1,674 | 1.756 |
| A2 | Kapalı | 69,843 | 0,154 | 1,713 | 1.312 |

İki koşunun ortalamasında açık kip derlemeye 19,243 s (%27,8) ekledi. Koşu p95’lerinin ortalaması ön plan mesajında 0,172 → 0,152 ms, deney penceresinin çiziminde 1,703 → 1,664 ms oldu. Çizim p99 ortalaması 2,237 → 2,339 ms yükseldi. Ön plan mesajı dört koşuda da aynı pencereye gitti ve 6.085 çağrının tümü yanıtlandı. Bu küçük farklar günlük kullanımda hissedilir bir akıcılık kazanımı göstermeye yetmiyor.

B1 ve B2’de `BelowNormal/eco` ilk kez sırasıyla 21,221 ve 17,511 s’de görüldü. Derlemenin bitişinden 8,689 ve 18,003 s sonra, aynı canlı işçiler tekrar `Normal/automatic` döndürdü. Kapalı koşularda iki ayar da başlangıç değerinde kaldı. Deney sonunda servis otomatik kip açık ve etkin işçi sıfır bildirdi. Yerel sonuçlar `artifacts/proc-03-b193cbbbcb784e48839c3c59c1cdaa43/results.json`, servis günlüğü `artifacts/proc-03-sustained.txt`. [Ölçüm yöntemi](RESEARCH.md#derleme-sırasında-pencere-yanıtı--2026-12-03) · [Karşılaştırma betiği](tools/Compare-BuildThrottle.ps1)

### PROC-02 ve PROC-04 · Kurulu uygulama kabulü · 2026-12-03

Acer Aspire A715-42G’de `fd4611d` tabanlı çalışma ağacıyla 12:40–12:43 (UTC+3) arasında Release, Core 56/56, Windows 18/18 ve iki canlı ETW testi geçti. Geçici LocalSystem servisinin seçtiği MSBuild işçisi PID 12356, oluşturulma zamanı FILETIME 134407645364407763, ölçülen CPU süresi 140,625 ms idi. Eski oluşturulma zamanı reddedildi. Bağımsız Windows geri okuması `Normal → BelowNormal → Normal` verdi. Tekrar isteği aynı journal kimliğini döndürdü. Standart istemcide ve güvenli modda yazım reddedildi. Geçici kurulum kaldırıldı.

Ardından normal LocalSystem servisi otomatik başlangıçla ve Agent oturum açılışı göreviyle kuruldu. Servis PID 28252, Agent PID 11512 ve etkileşimli oturum 5 olarak okundu. İlk kurulumda açılan WPF penceresinde 12:43:11 ölçümü seçildi. Ekranın PID sütunundaki 6180, 4, 4856, 23640, 23948, 15556 ve 6872 değerleri `8da89d6b-5615-456f-a006-9256d76e9cfe` kimlikli servis penceresiyle sırayla eşleşti. Kabul sonrasında normal servis ve tepsi çalışıyordu. Journal’da etkin kayıt ve çakışma sıfırdı. Yerel günlük `artifacts/acer-installed-session.txt`. Pencere açıkken yükseltilmiş PowerShell’den [masaüstü karşılaştırması](tools/Test-InstalledHistory.ps1) yeniden çalıştırılabilir.

### PROC-02 · Derleme işçisi önceliği · 2026-12-03

Acer Aspire A715-42G’de `fd4611d` tabanlı çalışma ağacında standart kullanıcıyla Release derlemesi 0 uyarı ve 0 hata verdi. Core 56/56, Windows 18/18 geçti. Windows testi sistemin 64 bit .NET Framework MSBuild işçisini başlattı (PID 21160, FILETIME 134407637745884500). İşçi için bir tik farklı oluşturulma zamanı reddedildi. `Idle` önceliği korundu. `Normal` önceliğinde uygulama ve bağımsız Windows geri okuması `BelowNormal` verdi. Tekrar denemede tek journal kaydı vardı. Geri alma sonrası Windows `Normal`, journal `Reverted` döndürdü. Geçici dizinde `MSBuild.exe` adını taşıyan ayrı bir süreç reddedildi. Yerel çıktı `artifacts/proc-02-priority-automatic.txt`.

Ayrı bir koşuda aynı Framework MSBuild test projesi tamamlandı ve çıkış kodu 0 verdi. CLI, PID 16888 için bir süreç örneğinde 515,625 ms CPU ve `ok` durumu okudu. Yerel çıktı `artifacts/proc-02-framework-fixture.txt`.

İlk koşuda UAC isteği iptal edildi. Sonraki yükseltilmiş oturumda [kurulu servis kabulü](#proc-02-ve-proc-04--kurulu-uygulama-kabulü--2026-12-03) geçti. Aşağıdaki komut, AdaptiveOS kurulu olmayan bir makinede geçici kurulumla aynı yaşam döngüsünü sınar.

```powershell
& .\tools\Test-Project.ps1 -WithService -RecordRevision *>&1 | Tee-Object artifacts\proc-02-service-priority.txt
```

### PROC-02 · Arka plan derleme işçisi seçimi · 2026-12-03

`fd4611d` tabanlı çalışma ağacında Acer’ın 5 numaralı oturumunda gerçek SDK MSBuild işçisi çalıştırıldı. Saat 12:01:17’de (UTC+3) aynı servis örnekleyicisi ve Core seçicisi, 15.020,67 ms pencerede 734,375 ms CPU kullanan PID 29460’ı seçti. Oluşturulma zamanı Windows FILETIME 134407620628647445, ön plan PID’si 9524’tü. İşçi kapatılınca aynı ölçüm penceresi güncel süreç listesiyle tekrar karşılaştırıldı ve aday listesinde bu kimlik kalmadı. Bu ölçüm standart kullanıcı belirteciyle yapıldı. Yerel günlük `artifacts/proc-02-candidate-live.txt`.

Aynı çalışma ağacında 12:02–12:04 arasında yükseltilmiş Windows PowerShell’den `tools\Test-Project.ps1 -WithService -RecordRevision` çalıştırıldı. Core 53/53, Windows 17/17. Agent yokken CLI `foreground-unavailable`, standart istemciyle `access-denied` döndürdü. Kurulu Agent ön plan PID’sini 9524 olarak bildirdi. CLI, LocalSystem servisi üzerinden ayrı MSBuild işçisini (PID 15968, FILETIME 134407622376358899, 750 ms CPU) buldu. İşçi kapanınca ikinci sorgudan çıktı. Test sonunda geçici servis, Agent görevi ve kurulum dizini kaldırıldı. Yerel günlük `artifacts/proc-02-service-20261203-120230.txt`. Aynı kontrol `just test-acer` içinde çalışır.

### PROC-01 ve PROC-04 · Kurulu servis oturumu · 2026-12-03

Yukarıdaki yükseltilmiş koşuda PROC-01’in canlı ETW testi, iki ayrı izleme oturumunda kendi çocuk sürecinin başlangıcını ve bitişini gözledi. Sonuç 2/2. PROC-04 için kurulu serviste `process-history` dizini ve ayrıntı sorgusu geçti. `f972127c-96cc-4131-96f5-c0fc9c22bd6c` penceresi sekiz süreç döndürdü. Standart kullanıcıda geçmiş sorgusu reddedildi. Tepside bir saat seçip görülen PID’yi karşılaştırma ve servisin boşta kaynak ölçümü bu koşuda yapılmadı. [Masaüstü kabul adımları](#proc-04--süreç-yükü-geçmişi--2026-12-03)

### PROC-02 · Süreç journal kurtarması · 2026-12-03

Acer’da `8d6ba76` tabanlı çalışma ağacında test süreci ayarları uyguladı ve journal’ı kapattı. Ayrı bir kurtarma işlemi servisin açılış ve çevrimdışı kaldırmada kullandığı kayıt tablosuyla aynı dosyayı açtı. Süreç önceliği, bellek önceliği, G/Ç önceliği, EcoQoS ve default CPU Sets özgün değerlerine döndü. Test süreci değerleri Windows’tan tekrar okudu. Dışarıdan değiştirilen öncelik korundu ve kayıt `Conflict` oldu.

Gerçek çocuk süreç kapandıktan sonra kaydı `Reverted` oldu. PID yeniden kullanımını temsil eden ayrı deneyde canlı test sürecinin PID’si ve bir tik farklı oluşturulma zamanı kullanıldı. Kurtarma bu kaydı kapattı ve canlı sürecin önceliği korundu. Release 0 uyarı, 0 hata, Core 50/50, Windows 17/17. Yerel günlük `artifacts/proc-02-recovery.txt`. Koşu standart kullanıcı oturumunda ayrı işlemlerle yapıldı. Kurulu LocalSystem servisinin SCM üzerinden yeniden başlatılması bu koşunun dışında kaldı.

### PROC-04 · Süreç yükü geçmişi · 2026-12-03

`8d6ba76` tabanlı çalışma ağacında Release derlemesi 0 uyarı, 0 hata verdi. Geçmiş modeli ve IPC sınırı dahil Core 50/50, Windows 15/15 geçti. Yerel otomatik koşu `artifacts/history-automatic.txt`. Servis kurulumuna ihtiyaç duymayan ölçümde aynı örnekleyici ve geçmiş sınıfı bir Windows test sürecinde çalıştırıldı. İlk pencere ısınmaya ayrıldı.

| Hedef aralık | Ölçülen pencere | Duvar süresi | Süreç CPU zamanı | Bir mantıksal CPU | Yerel günlük |
|---|---:|---:|---:|---:|---|
| 5 s, ilk sürüm | 12 | 60.168,6 ms | 203,125 ms | %0,338 | `artifacts/history-cost.txt` |
| 5 s, tampon yeniden kullanımı ve UTC dönüşümü | 12 | 60.145,5 ms | 125,000 ms | %0,208 | `artifacts/history-cost-reuse.txt` |
| 15 s, servis kadansı | 6 | 90.073,1 ms | 109,375 ms | %0,121 | `artifacts/history-cost-service.txt` |

Kurulu LocalSystem servisinin toplam boşta CPU maliyeti ayrıca ölçülecek. Servis geçmiş için 15 saniyelik pencere, istek üzerine açılan `process-watch` 5 saniyelik pencere kullanır.

**Sabah Acer kabulü.** Aynı çalışma ağacında, oturum açmış kullanıcının yükseltilmiş PowerShell penceresinden aşağıdaki koşuyu başlatın. Geçici servis ve Agent kurulumları test sonunda kaldırılır. Beklenen kanıtlar ETW çocuk sürecinin iki koşuda başlama/bitişi, `Service process history OK`, standart kullanıcıya geçmiş erişiminin reddi ve `PROC-04 desktop history verified` satırıdır. Betik masaüstü adımında belirli bir saat verir. Tepside **Süreç yükü geçmişi** penceresinde o saati seçip görünen bir PID’yi terminale yazın. Betik PID’yi aynı pencerenin servis yanıtıyla karşılaştırır.

```powershell
Start-Transcript -Path ".\artifacts\acer-morning-$(Get-Date -Format yyyyMMdd-HHmmss).txt"
try { & .\tools\Test-Project.ps1 -ObserveHistory -WithMeasurements }
finally { Stop-Transcript }
```

### PROC-02 · Sahipli işçide CPU tavanı ve affinity · 2026-12-03

Acer’da `8d6ba76` tabanlı çalışma ağacı ve SDK 10.0.404 ile Release derlendi. 0 uyarı, 0 hata. `AdaptiveOS.Windows.Tests.exe --job-cpu` standart kullanıcı oturumunda geçti. Testin açtığı çocuk süreç, komutu beklerken AdaptiveOS’a ait Job Object’e alındı. Üyelik öncesi affinity erişimi reddedildi. Tek işlemci grubunda affinity maskesi `FFF → 1 → FFF` oldu. İki yazım da bağımsız `Process.ProcessorAffinity` okumasıyla doğrulandı.

İş nesnesinde CPU tavanı `off → 100 → off` olarak geri okundu (100 birim = %1). Her biri yaklaşık 1,5 saniye süren tek iş parçacıklı yükte, bir mantıksal CPU’ya göre kullanım sırasıyla %100,00, %17,22 ve %98,96 oldu. Önceki koşu %100,00, %13,94 ve %98,96 verdi. Bunlar kısa pencere ölçümleridir. Journal iki ayar için de `Reverted` döndürdü. İş nesnesinin son tutamacı kapandığında sahipli çocuk süreç sonlandı. Yerel kanıtlar `artifacts/proc-02-job.txt` ve `artifacts/proc-02-job-affinity.txt`.

### PROC-02 · Öncelik sınıfı · 2026-12-03

Acer’da `cpu-sets` 12 mantıksal işlemci, 6 çekirdek indeksi, bir işlemci grubu ve iki son düzey önbellek indeksi bildirdi. Bu açılışta küme ID’leri 256–267 idi. Windows test sürecinin varsayılan CPU Set seçimi `default → 256 → default` olarak geri okundu. Aynı toplu koşuda dört diğer eyleyici de geri alındı. Release 0 uyarı, 0 hata, Core 49/49, Windows 15/15. Yerel günlük `artifacts/proc-02-cpusets.txt`.

Takip koşularında aynı Acer’da bellek önceliği `5 → 3 → 5`, EcoQoS `automatic → eco → automatic`, G/Ç önceliği `normal → low → normal` döngülerini tamamladı. Her ayarın yazımı ve geri alması ayrı journal kaydından doğrulandı. Yerel günlükler `artifacts/proc-02-settings.txt` ve `artifacts/proc-02-io.txt`.

Acer’daki Windows test süreci kendi tutamacını kullandı. PID ve oluşturulma zamanı aynı tutamaçtan okundu. Başlangıç sınıfı `Normal` idi. Journal `BelowNormal` uyguladı ve Windows aynı sınıfı geri okudu. Journal kapatılıp yeniden açıldı, kayıt uzlaştırıldı, özgün değer geri yüklendi. Windows son okumada `Normal`, journal `Reverted` verdi. Farklı hedef kimliği reddedildi. Taban `8d6ba76` ve çalışma ağacı değişiklikleri, Release 0 uyarı, 0 hata. Core 49/49 ve Windows 14/14. Yerel günlük `artifacts/proc-02-priority.txt`.

### AC-01 · Servis ve sürücü envanteri · 2026-12-03

03:50:44 (UTC+3), `8d6ba76` tabanlı çalışma ağacı. Standart oturumda `anti-cheat-status` beş kayıt buldu. Vanguard çekirdek sürücüsü `vgk` çalışıyordu. `vgc`, `EasyAntiCheat_EOS`, `EAAntiCheatService` servisleri ve `EAAntiCheat` sürücüsü durmuştu. Beş ad ve durum bağımsız `Win32_Service` ve `Win32_SystemDriver` okumalarıyla eşleşti. Yerel kayıt `artifacts/ac-01-inventory.json`. Release testleri Core 49/49, Windows 13/13 geçti. Oyun içi uyumluluk kabulü açık.

### PROC-01 · ETW cihaz kontrolü · 2026-12-03

Saat 03:48 (UTC+3), `8d6ba76` tabanlı çalışma ağacı, SDK 10.0.404. Yerel Microsoft-Windows-Kernel-Process sağlayıcısında süreç anahtarı 0x10, başlangıç olayı 1 (v0–4), bitiş olayı 2 (v0–2). PID’den sonraki oluşturulma zamanı, başlangıç v3 ve bitiş v2 ile eklenen 64 bit sıra numarası kadar kayıyor. Release derlemesi geçti. Core 48/48, Windows 13/13. Kayıp testi üç ayrı sayacı yapay olarak artırdı, her değişimde canlı süreç listesinin yenilendiğini ve eski bir olayın elendiğini doğruladı. Yerel günlük `artifacts/proc-01-automatic.txt`.

Standart Windows oturumunda `process-events 2` çağrısı `StartTraceW` aşamasında Win32 hata 5 ile döndü. Canlı ETW kabulü için aynı çalışma ağacında yükseltilmiş PowerShell’den aşağıdaki komutu çalıştırın. Test iki kısa oturumda kendi çocuk sürecinin PID ve oluşturulma zamanına ait başlama ve bitiş olaylarını arar. Beklenen sonuç `2 passed, 0 failed`. Çıktı `artifacts/proc-01-live.txt` dosyasında toplanır.

```powershell
& .\tests\AdaptiveOS.Windows.Tests\bin\Release\net10.0-windows\AdaptiveOS.Windows.Tests.exe --process-events 2>&1 | Tee-Object artifacts\proc-01-live.txt
```

### PROC-01 · Süreç ölçümü · 2026-12-03

`process-watch 2` ile 03:58:44 ve 03:58:49’da (UTC+3) iki ardışık pencere alındı. Süreler 5.011,4843 ms ve 5.080,4912 ms, her iki pencerede de 329 süreç vardı. Sayaçların bir önceki pencerenin bitişinden itibaren izlenmesi kısa dönem CPU ve G/Ç geçmişini verir. `process-watch 0` kullanım hatasıyla (kod 2) kapandı.

Acer’da `8d6ba76` tabanlı çalışma ağacındaki yeni sensör SDK 10.0.404 ile Release derlendi. 0 uyarı, 0 hata. Core 48/48 ve Windows 11/11 geçti. Windows testi kendi PID’sinde oluşturulma zamanını ve CPU süresini `System.Diagnostics.Process` ile karşılaştırdı. Core testi aynı PID ve bir tik farklı oluşturulma zamanıyla iki ayrı sürecin sayaçlarını ayırdı.

- **Canlı örnek.** Saat 03:34:25’te (UTC+3) `AdaptiveOS.Cli process-sample` 1.026,5221 ms pencerede 329 süreç döndürdü. Hepsinin iki okumada da eşleşen kimliği ve geçerli sayaç farkı vardı.
- **Kontrollü G/Ç.** Saat 03:37:04’te PowerShell test süreci ölçüm sırasında geçici dosyaya 256 KiB yazdı, dosyadan 64 KiB okudu. CLI aynı PID için 262.144 bayt yazma ve 65.536 bayt okuma bildirdi. 1.012,3422 ms pencerenin içinde üretilen CPU yükü 125 ms, CLI çağrısını çevreleyen Windows süreç CPU ölçümü 859,375 ms idi. CLI pencere içinde 843,75 ms ölçtü.

### F2-01 ve F2-03 · Acer doğrulaması · 2026-12-03

Bu koşunun yerel arşivi `artifacts/acer-f2-8d6ba76-20261203-031034.txt`, SHA-256 `B5BD3ECA333F0C248577A88EE51938A12FDFBCCF48BF48D9194EE6714D480C8F`.

`artifacts/acer-test.txt` içindeki 03:10–03:17 koşusu, `just test` menüsündeki 2. seçeneği ve `8d6ba76569e8ee22605a4fedab21449092cb3eeb` revizyonunu kapsıyor. Windows build 26300, SDK 10.0.404. Release derlemesi 0 uyarı, 0 hata verdi. Core 45/45 ve Windows 9/9 geçti. Saatler UTC+3.

**F2-01 tamamlandı.** İzleyici, çıkarma isteminden önce 03:11:03,351’de prizde bir zamanlayıcı örneği aldı. İstemin ardından 03:11:11,452’de `acLine=offline`, tekrar takma isteminin ardından 03:11:17,433’te `acLine=online` kaydetti. Her iki geçişte de `wake=power-notification` ve `notificationError=0` görüldü.

**F2-03 tamamlandı.** Pilde boşta ölçüm 03:11:30–03:17:46 arasında yapıldı. Başlangıç, ara ve son kontrollerde kaynak `offline`, etkin plan `30e93741-37a3-4abc-9ea9-150043a71d72` idi. Pil %69’dan %65’e indi. Priz satırı aynı planla daha önce alınan ölçümdür. [Priz koşusunun kaydı](#f2--acer-toplu-koşusu--2026-12-03)

| Güç kaynağı ve revizyon | İzleyici açıkken sistem CPU’su | İzleyici kapalıyken sistem CPU’su | Fark (yüzde puanı) |
|---|---:|---:|---:|
| Priz · `d347f10` | %5,02 (186,634 s) | %4,90 (180,371 s) | +0,12 |
| Pil · `8d6ba76` | %8,44 (189,127 s) | %7,98 (181,912 s) | +0,46 |

Pilde CLI izleyicisi 36 aralıkta 180,307 s çalıştı ve 562,5 ms işlemci süresi kullandı (tek mantıksal CPU’nun %0,312’si). Çalışma kümesi 31,59–33,10 MiB, örneklenen en yüksek private bytes 8,92 MiB oldu.

### F2 · Acer toplu koşusu · 2026-12-03

`d347f104ab089baa56197595b38aee2c46998c77`, temiz çalışma ağacı, Windows build 26300, PowerShell 5.1 ve SDK 10.0.404. Release 0 uyarı, 0 hata, Core 45/45 ve Windows 9/9. Saatler 3 Aralık, UTC+3.

- **F2-01, kısmi.** Tek CLI örneği 02:54:25,279’da `online` idi. Ayrı izleyici 02:54:52,222’de açıldığında kaynak zaten `offline` idi. Bu nedenle başlangıç kontrolü 15 saniyede zaman aşımına uğradı. Uyku için açık kalan izleyici ise 02:55:26,724’te `offline`, 02:55:27,785’te `online` gördü. İkinci örnek `wake=power-notification`, `notificationError=0` ve 1.061 ms pencere verdi. Pil → priz bildirimi doğrulandı. Priz → pil bildirimi bekleniyor.
- **F2-02, tamamlandı.** Uyku öncesindeki son örnek 02:56:02,825’te 5.002,5 ms, uyanıştaki ilk örnek 02:57:33,608’de 90.960,3 ms ölçüm penceresi verdi. İkisinde de `cpuStatus=ok`. İlk pencere uyku aralığını kapsadı. Sonraki pencere 1.014,5 ms, yük düşüşünü izleyen pencere 5.011,2 ms oldu. İzleme normal aralığına döndü. `powercfg /lastwake` bir uyanış ve AMD USB xHCI denetleyicisi raporladı.
- **F2-03, priz koşusu tamamlandı.** 02:58:25,903–03:04:38,217 arasında boşta masaüstü, plan `30e93741-37a3-4abc-9ea9-150043a71d72`, pil %57 → %63. Windows CPU sayacı izleyici açıkken 186,634 s boyunca %5,02, kapalıyken 180,371 s boyunca %4,90 ölçtü. CLI 36 aralıkta 180,325 s boyunca 265,625 ms CPU süresi (%0,147 tek mantıksal CPU), 31,75–33,28 MiB çalışma kümesi ve en fazla 9,09 MiB private bytes kullandı. Pil adımına girildiğinde kaynak hâlâ `online` idi, pil koşusu başlamadı.

### F2-01 · Acer ilk koşusu · 2026-12-03

`e25c8b33394ec2a3a76227cdaec349eec588748e`, temiz çalışma ağacı, Windows build 26300 ve Windows PowerShell 5.1. İlk örnek 02:49:32,827’de (UTC+3) `online`, `wake=power-notification` ve `notificationError=0` verdi. 02:49:33,897’deki zamanlayıcı örneği de `online` idi. İlk bildirim, adaptörü çıkarma isteminden önce kaydedildi.

02:49:33,903’teki çıkarma isteminden sonra dokuz zamanlayıcı örneği geldi. Sonuncusu 02:50:14,988’deydi. Hepsi `online` kaldı, pil %47’den %48’e çıktı ve etkin plan GUID’si `30e93741-37a3-4abc-9ea9-150043a71d72` olarak kaldı. Koşu 45 saniyede zaman aşımına uğradı ve takma adımına geçmedi. İstemden sonra fiziksel çıkarma anına dair bağımsız gözlem bulunmadığı için geçişin neden görülmediği açık. Yeniden koşuda adaptör çıkarıldığında Windows pil göstergesi de kontrol edilecek.

### CORE-03 · Acer doğrulaması · 2026-12-03

`a1a37205a27ccaeeea4dc337b1f07d7066089982` ve SDK 10.0.404 ile `just test-acer` içindeki CORE-03 aşaması tamamlandı. Canlı örnek 3 Aralık 02:14:43’te (UTC+3), cihaz pilde ve şarj %69 iken alındı. Release 0 uyarı, 0 hata, Core 45/45 ve Windows 9/9. CLI CPU %22,92 ve `windowMs=1012.4` verdi.

- LocalSystem kurulumu, pipe ACL okuması ve kaldırma geçti. Pilli koşuda yükseltilmemiş istemci durum okuyabildi. `restore-all`, doğrulama yazımı ve kurulu çalışma zamanı yapılandırmasına yazma reddedildi.
- Sahte eyleyici uygulandı ve geri okundu. SCM ilk kesintiden sonra yeni PID ile başladı ve etkin kayıt uzlaştırıldı. Açık geri alma journal ve dosya üzerinden doğrulandı.
- Üçüncü kesinti sonrası güvenli mod etkinleşti ve dosya otomatik geri alındı. Güvenli mod yazımı reddetti, temiz yeniden başlatmada korundu ve yönetici isteğiyle sıfırlandı. Kaldırma bir etkin kaydı çevrimdışı geri aldı. Günlük `CORE-03 service validation passed.` satırını içeriyor.

### CORE-04 · Acer masaüstü doğrulaması · 2026-12-03

`5160830b10ac19c94f0865c4f133e87bd7358bb2` ile 02:29–02:31 (UTC+3) arasında oturum 5’te 60 durum yanıtı alındı. Ön plan PID’si altı farklı değer aldı ve gözlem zamanı olaylarla değişti. PID 5380 için `fullScreen` 02:29:42’de `true`, 02:30:05’te `false` görüldü.

Sahte eyleyici uygulanınca `activeEntries=1` ve `validationApplied=true` görüldü. Fiziksel Ctrl+Alt+Shift+R sonrası 02:32:09’da, cihaz pilde ve şarj %57 iken geri okuma `activeEntries=0`, `validationApplied=false`, `conflicts=0` verdi. Çevrimdışı kaldırma 0 etkin kayıt raporladı, SCM kaydı silindi ve transcript kapandı.

Oturum örneklerinde `presence=0` görüldü. Ekran kilidi ve kilidi açma, ayrı cihaz gözlemi olarak açık.

### CORE-04 · Acer otomatik doğrulaması · 2026-12-03

`Test-Agent.ps1` koşusu `CORE-04 automated agent validation passed.` ile tamamlandı. Günlükte commit kimliği yok. İlk örnek 3 Aralık 02:22:11’de (UTC+3) oturum 5’ten geldi. Ön plan PID’si 28604, boşta kalma süresi 15.922 ms, `fullScreen=false` ve `hotKeyRegistered=true`.

- Oturum açılışı görevi ve izinleri doğrulandı. CLI `restore-all` ve Agent’a gönderilen `WM_HOTKEY` mesajı, sahte eyleyiciyi ayrı ayrı geri aldı. Her ikisinde journal ve test dosyası geri okundu.
- Kaldırma sırasında etkin kayıt sayısı 0’dı. Geçici kurulumun kaldırılması geçti.
- Uygulama geçişleri, tam ekran ve fiziksel Ctrl+Alt+Shift+R sonucu ayrı koşuda kaydedildi. [Acer masaüstü doğrulaması](#core-04--acer-masaüstü-doğrulaması--2026-12-03)

### CORE-04 · Acer ara doğrulaması · 2026-12-03

`a1a3720` koşusunda oturum açılışı görevi ve izinleri doğrulandı. Kurulu Agent, oturum 5’te ön plan PID’si, boşta süre ve kısayolun kaydedildiği bilgisini servise iletti. CLI `restore-all` marker ve journal üzerinden doğrulandı.

Test, kısayol mesajını göndermeden önce Agent’ın gizli olay penceresini bulamadı. Geçici kurulum kaldırılırken kalan marker çevrimdışı geri alındı. Test artık yalnız Agent PID’sine ait pencereleri inceliyor ve gizli pencerenin adını doğrudan `WM_GETTEXT` ile okuyor. Düzeltilen test, yukarıdaki otomatik koşuda Agent kısayolunun geri almasını doğruladı. [Win32 pencere metni](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowtextw)

### CORE-03 · Acer ara doğrulaması · 2026-12-03

`68052807875dc8f257808540a72dcd173bfb6622` ve SDK 10.0.404 ile yükseltilmiş PowerShell’de `just test-acer` çalıştırıldı. CLI canlı örneği 3 Aralık 02:08:44’te (UTC+3), cihaz pilde ve şarj %73 iken alındı.

- Release derlemesi 0 uyarı, 0 hata. Core 45/45, Windows 9/9. CLI örneği `cpuStatus=ok`, CPU %16,86 ve `windowMs=1007.5` verdi. Etkin plan `30e93741-37a3-4abc-9ea9-150043a71d72`.
- Normal servis SCM’de `LocalSystem`, `Auto` ve `Running` olarak görüldü. Pipe üzerinden canlı örnek geldi ve güç bildirimi hata kodu 0 oldu. Doğrulama yazımı `validation-disabled` döndürdü. Normal ve geçici doğrulama kurulumları kaldırıldı.
- Doğrulama kurulumunda başlangıç kaydı boştu. Pipe ACL okumasında SYSTEM sahibi ve tam yetkili, etkileşimli kullanıcı okuma/yazma yetkili, Network SID erişimi reddedilmişti.
- Yükseltilmemiş istemci görevi 30 saniye içinde sonuç dosyası üretmedi. Günlük görev sonuç kodunu içermiyor. Cihaz pildeydi ve görev varsayılan pil kısıtını kullanıyordu. Test betiği, görevin pilde çalışmasına izin verecek ve zaman aşımında görev sonucunu gösterecek şekilde güncellendi. [Görev Zamanlayıcı pil varsayılanı](https://learn.microsoft.com/en-us/windows/win32/taskschd/taskschedulerschema-disallowstartifonbatteries-settingstype-element)
- Yükseltilmemiş istemci yetkisi, üç çökme sonrası güvenli mod, CORE-04 Agent ve iki telemetri karşılaştırması sonraki toplu koşuyu bekliyor.

### CORE-02 · Acer doğrulaması · 2026-12-03

`1290c5f624211916444f063e4ae337c1729d210a` ve SDK 10.0.404 ile `just test` tamamlandı. Canlı örnek 3 Aralık 01:30:59'da (UTC+3), cihaz prize bağlı ve pil %100 iken alındı. Etkin plan `30e93741-37a3-4abc-9ea9-150043a71d72`.

- Release derlemesi 0 uyarı, 0 hata. Core 43/43 (sahte eyleyiciyle journal kesintisi, eşzamanlılık ve geri alma dahil), Windows 9/9. Canlı örnek `cpuStatus=ok`, CPU %12,70 ve `windowMs=1002.3` döndürdü.
- Kaynak kullanımı 18 aralıkta 90,095 s. CLI 140,625 ms CPU zamanı (%0,156 tek mantıksal CPU), 31,60–32,25 MiB çalışma kümesi ve 8,62 MiB en yüksek private bytes kullandı. İlk güç bildiriminin hata kodu 0.
- Yedi karşılaştırma aralığında CLI %6,52 (35.116,1 ms), PerfOS %6,54 (35.059,4 ms) ölçtü. Toplam bellek iki kaynakta da 33.649.389.568 bayt. Ayrı okunan kullanılabilir bellek CLI'de 17.042.100.224, Windows'ta 17.066.655.744 bayt.

### CORE-01 · Acer doğrulaması · 2026-12-03

`f78a153ff5b4f0493b446ecbe28c943d17a85ad1` ve SDK 10.0.404 ile `just test` çıktısı (`artifacts/acer-test.txt`) doğrulandı. Canlı örnek 3 Aralık 01:19:50'de (UTC+3), cihaz prize bağlı ve pil %100 iken alındı. Etkin plan `30e93741-37a3-4abc-9ea9-150043a71d72`.

- Release derlemesi 0 uyarı, 0 hata. Core 29/29 (eşzamanlı snapshot testi dahil), Windows 9/9. Canlı örnek `cpuStatus=ok`, CPU %15,39 ve `windowMs=1001` döndürdü.
- Kaynak kullanımı 18 aralıkta 90,093 s. CLI 187,5 ms CPU zamanı (%0,208 tek mantıksal CPU), 31,46–32,15 MiB çalışma kümesi ve 8,51 MiB en yüksek private bytes kullandı. İlk güç bildiriminin hata kodu 0.
- Yedi karşılaştırma aralığında CLI %7,08 (35.110,4 ms), PerfOS %7,09 (35.052,8 ms) ölçtü. Toplam bellek her iki kaynakta 33.649.389.568 bayt. Ayrı okunan kullanılabilir bellek CLI'de 17.031.856.128, Windows'ta 17.064.767.488 bayt.

### Önceki ölçümler

CPU ve bellek karşılaştırmasını [Compare-Telemetry.ps1](tools/Compare-Telemetry.ps1) betiğiyle tekrarlayabilirsiniz.

Son derlemede betiğin ikinci koşusu yedi aralıkta CLI için %15,22 (31.153,5 ms), PerfOS için %15,16 (31.086,2 ms) verdi. Toplam bellek yine iki kaynakta 33.649.389.568 bayttı.

- **CPU çapraz kontrolü.** Aynı izleme koşusunda ilk olay örneğinden sonra yedi ardışık CLI penceresi alındı. `Win32_PerfRawData_PerfOS_Processor` sınıfının `Name='_Total'` örneği başlangıç ve bitişte bağımsız okundu. Referans yüzde = 100 × (1 − ΔPercentProcessorTime / ΔTimestamp_Sys100NS). CLI yüzdeleri gerçek pencere süreleriyle ağırlıklandırıldı. CLI 19.108,3 ms için %22,48, PerfOS 19.047,6 ms için %22,45 verdi. Fark 0,03 yüzde puanı. Pencereler ayrı sorgularla açılıp kapandı.
- **Bellek ve plan.** İki kaynakta toplam fiziksel bellek tam eşleşti. CLI kullanılabilir belleği 16.190.582.784 bayt, hemen sonraki WMI okuması 16.216.973.312 bayt verdi. Snapshot öncesi/sonrası powercfg aynı özel planı gösterdi. Dosya yeniden açıldı, özgün durum tanındı, aynı hedefe ikinci kayıt reddedildi.
- **Bildirim ve kapanış.** Kayıt dönüşü 0. Windows'un ilk güç bildirimi ve sonraki zamanlayıcı örnekleri görüldü. Sınırlı izleme istenen satır sayısında bitti. Sürekli izleyiciye terminalde Ctrl+C gönderildi, ayrı bir işlem tutamacı CLI çıkış kodunu 130 olarak doğruladı. Fiziksel fiş geçişi ölçülmedi.
- **Derleme ve test.** Son Release derlemesinde 0 uyarı, 0 hata. 26 otomatik test geçti. Her iki projede doğrudan ve geçişli harici NuGet paket sayısı 0.

| Release koşusu, priz bağlı | Süre | Süreç CPU süresi | Bir mantıksal CPU yüzdesi | Çalışma kümesi | Örneklenen en yüksek private bytes |
|---|---:|---:|---:|---:|---:|
| İlk sürüm, değişken 1/5 s aralık, 12 aralık | 32,111 s | 125 ms | %0,389 | 32,71–33,09 MiB | 8,70 MiB |
| Son sürüm, 5 s hedef aralık, 18 aralık | 90,154 s | 156,25 ms | %0,173 | 32,64–33,26 MiB | 8,61 MiB |

Yeniden ölçmek için [Measure-Monitor.ps1](tools/Measure-Monitor.ps1) betiğini `-Intervals 18` ile çalıştırın. Betik ilk kaydı ısınmaya ayırır, yalnız CLI sürecinin CPU zamanı ve bellek sayaçlarını okur. Çalışma kümesi paylaşılan sayfaları da içerebilir. Sonuçlar bu makine ve bu masaüstü yükü içindir. Uzun dönem ortalaması, fan sesi, watt veya pil ömrü ölçülmedi.
