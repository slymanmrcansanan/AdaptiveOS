# AdaptiveOS mimarisi

Bir standart kullanıcı süreci ve iki derleme projesi vardır. [CLI](src/AdaptiveOS.Cli) ölçer ve JSON üretir. [Test programı](tests/AdaptiveOS.Tests) aynı hesaplama ve dosya kodunu çalıştırır.

## Proje düzeni

| Konum | Sorumluluk |
|---|---|
| [AdaptiveOS.sln](AdaptiveOS.sln) | Ürün ve test projelerini birlikte derler. Test projesi CLI projesine başvurur. |
| [src/AdaptiveOS.Cli](src/AdaptiveOS.Cli) | `Program.cs` komutları ve JSON çıktısını, `Monitor.cs` örneklemeyi yönetir. `WindowsTelemetry.cs` ve `PowerNotifications.cs` Windows çağrılarını, `HardwareInventory.cs` envanteri, `PlanSnapshot.cs` plan kaydını içerir. |
| [tests/AdaptiveOS.Tests](tests/AdaptiveOS.Tests) | Üretim kodunun sayaç, zamanlama ve dosya davranışlarını denetler. |
| [tools](tools) | Doğrulama, karşılaştırma ve cihaz tanısı için elle çağrılan PowerShell betikleri. |
| [global.json](global.json) ve [Directory.Build.props](Directory.Build.props) | İlki SDK seçimini, ikincisi hedef platform, null denetimi, örtük using ve derleyici uyarı politikasını tanımlar. Projelerde yalnız projeye özel ayarlar tutulur. |
| `.tools/`, `bin/`, `obj/`, `artifacts/` | Sırasıyla yerel geliştirme araçları, derleme ürünleri, ara dosyalar ve yerel deney çıktıları. Bu dizinler kaynak dağıtımına girmez. |

## Masaüstü arayüzü kararı · 2 Aralık 2026

**İlk tepsi uygulaması için WPF seçildi.** İhtiyaç bir bildirim alanı simgesi, kısa bir menü ve istek üzerine açılan tek durum penceresi. Referans makinede zaten bulunan .NET 10 Desktop Runtime hem WPF'yi hem Windows Forms'un `NotifyIcon` bileşenini içeriyor. Böylece CLI için kullanılan C# araç zinciriyle devam edebiliriz. Bu bir bakım ve dağıtım kararıdır. [Microsoft .NET Desktop Runtime](https://learn.microsoft.com/en-us/dotnet/core/install/windows) · [NotifyIcon](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.notifyicon?view=windowsdesktop-10.0)

| Ölçüt | WPF | WinUI 3 |
|---|---|---|
| Tepsi ve pencere ömrü | `NotifyIcon` menü ve olayları karşılar. `OnExplicitShutdown` ile son pencere kapanınca simge çalışmaya devam edebilir. | Aynı bildirim alanına Win32 Shell üzerinden erişilebilir. Simgenin ve XAML penceresinin ömrü uygulamada yönetilir. |
| Boşta CPU ve bellek | Pencereyi ilk tıklamaya kadar oluşturmadan mesaj beklenebilir. İlk açılışta yüklenen WPF kaynaklarının bir kısmı sonradan süreçte kalabilir. | Pencere oluşturmayı erteleme ve arka plan örneklemesini durdurma burada da mümkündür. XAML ve Windows App SDK yükünün büyüklüğü uygulama ve dağıtıma bağlıdır. |
| Dağıtım ve güncelleme | Framework-dependent dağıtım için hedef bilgisayarda uyumlu .NET Desktop Runtime gerekir. Mevcut CLI yalnız .NET Runtime kullanır. | C# yığınına Windows App SDK eklenir. Paylaşılan runtime kullanılırsa kurulumunu, uygulamaya dahil edilirse boyutunu ve güncellemelerini dağıtım planına almak gerekir. |
| Arayüzün bakım maliyeti | Özet ekranı için yerleşik kontroller yeterli. Özel tema veya üçüncü taraf tepsi paketi gerekmiyor. | Fluent denetimleri ve güncel Windows görünümü zengin bir arayüzde avantaj sağlar. Bugünkü tek ekran bu avantajdan az yararlanır. |

Tepsi, Windows Shell'in bildirim alanıdır. UI teknolojisi tek başına CPU veya bellek sıralaması vermez. Acer'da ölçülen %0,173 CPU ve 32,64–33,26 MiB çalışma kümesi izleme yapan **CLI** değerleridir. WPF ve WinUI 3 arasında aynı iş yüküyle cihaz testi yapılmadı. [Windows bildirim alanı](https://learn.microsoft.com/en-us/windows/win32/shell/notification-area) · [WPF uygulama ömrü](https://learn.microsoft.com/en-us/dotnet/api/system.windows.application.shutdownmode?view=windowsdesktop-10.0) · [WinUI 3](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/) · [Windows App SDK dağıtımı](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/deploy-overview)

**Çalışma biçimi.** Standart kullanıcı oturumunda tek masaüstü süreci simgeyi ve güç kaynağı bildirimini yönetir. Tepside beklerken düzenli CPU/RAM örneklemesi ve ekran yenilemesi durur. Pencere açıldığında örnekleme başlar. Pencere kapanınca görünüm abonelikleri ve zamanlayıcıları bırakılır. Menüdeki Çıkış simgeyi ve bildirim kaydını bırakıp süreci sonlandırır. Bugün `Monitor.Run` ölçümü `Program.Emit` ile doğrudan konsola yazar. Arayüz uygulanırken önce bu iki sorumluluk ayrılır. CLI ve WPF aynı ölçümü süreç içinde kullanır ve JSON sözleşmesi testle korunur.

**İlk kabul deneyi.** Aynı Acer'da x64 Release, sabit güç planı ve eş iş yüküyle şu durumlar ayrı ölçülür: uygulama kapalı, yalnız tepsi (pencere hiç açılmamış), pencere açık ve pencere kapatıldıktan sonra tepsi. Önerilen yöntem her durumu 10 dakika, üç tekrarla pilde ve prizde gözlemlemektir. Süreç CPU süresi, çalışma kümesi, private bytes, zamanlanmış örnek sayısı ve ilk pencere açılış süresi kaydedilir. Aç/kapa tekrarlarında bellek eğilimi, Explorer yeniden başladıktan sonra simgenin geri gelişi ve Çıkış'tan sonra işlemin sonlanması sınanır. Periyodik örnekleme sürerse veya bellek tekrarlı açılışlarda sürekli büyürse önce yaşam döngüsü düzeltilir. Maliyet hâlâ hedef kullanımı engelliyorsa aynı simge, pencere ve örnekleyiciyle küçük bir WinUI 3 karşılaştırması kararı yeniden açar. [Cihazdaki başlangıç ölçümleri](HARDWARE.md)

## Uygulanan kararlar

| Karar | Gerekçe |
|---|---|
| C# ve .NET 10, framework-dependent Release | Hedefte runtime var. Gereken Win32 arayüzleri P/Invoke ile çağrılabiliyor. C, C++ veya Rust ancak ölçülmüş bir maliyet ya da eksik bir arayüz gerektirirse yeniden değerlendirilir. |
| Standart kullanıcı CLI'si | Ölçüm için LocalSystem, sürekli servis, IPC ve UI gerekmiyor. OEM yetenek sorgusu ayrı, elle çalıştırılan bir tanıdır. |
| Kaynak dosyası düzeyinde modülerlik | Windows okumaları, zamanlama, güç olayları, envanter ve snapshot ayrı dosyalardadır. OEM sağlayıcısı eklenirse model, BIOS, komut ve birim doğrulaması o sağlayıcıya ait olacaktır. |
| İstek üzerine JSON/JSONL | Varsayılan tek örnekten sonra işlem kapanır. İzleme açıkça başlatılır. Her satır stdout'a yazılır. Veritabanı, olay veri yolu ve otomatik başlangıç gerekmiyor. |

## Ölçüm sözleşmesi

- CPU meşguliyeti iki `GetSystemTimes` okumasının farkından hesaplanır. Payda Δkernel + Δuser, pay ise payda − Δidle değeridir. Kernel sayacı boş zamanı içerir. Sonuç aralıkta meşgul geçen zamanın yüzdesidir. Frekansla ağırlıklandırılmış “Processor Utility” farklı bir ölçüdür. Geçersiz fark ve birden çok işlemci grubu durum kodu ve `null` üretir. [GetSystemTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes)
- `Stopwatch` iki CPU okuması arasındaki süreyi, UTC kaydın oluşturulma anını verir. Bellek, güç kaynağı ve plan ardışık okunur. Fiziksel bellek bayt, pil doluluğu yüzde cinsindendir. Pil yoksa veya doluluk bilinmiyorsa yüzde `null` olur. Gerekli bir API başarısızsa stderr ve kod 1 ile çıkılır. [Bellek API'si](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex) · [Güç durumu alanları](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-system_power_status)
- `watch` AC/DC bildiriminde beklemeden çıkar. Windows kayıt anında mevcut durum için de bildirim gönderebilir. Bu yüzden `wake=power-notification` tek başına fişin çekildiği anlamına gelmez. En kısa örnekleme penceresi 250 ms'dir. Kayıt başarısızsa `notificationError` Win32 kodunu taşır ve zamanlayıcı çalışmaya devam eder. Callback yalnız bir bekleme nesnesini işaretler. [Bildirim API'si](https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powersettingregisternotification)
- İlk hedef aralık 1 s. Prizde CPU ≥ %40 iken 1 s, ≤ %20 iken 5 s seçilir. Arada önceki seçim korunur. Pilde, kaynak veya CPU bilinmiyorsa 5 s seçilir. Eşikler yalnız örnekleme sıklığını değiştirir.
- Envanter istendiğinde kayıtlı BIOS, CPU ve ekran sürücüleri okunur. Geçmiş sürücü kayıtları da bulunabilir. İzleme döngüsü GPU arayüzü açmaz. Sıcaklık, fan ve dGPU güç durumu ayrı alanlarla ölçülmemiş olarak raporlanır. [Windows D3 alt durumları](https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/device-sleeping-states)

## Geri alma sınırı

`snapshot` etkin plan GUID'sini, UTC ve şema sürümünü makine/kullanıcı kapsamıyla kaydeder. API'nin ayırdığı GUID belleği `LocalFree` ile serbest bırakılır. Aynı dizindeki geçici dosya diske boşaltılır ve mevcut hedefi ezmeden taşınır. Kapsam özeti dijital imza sağlamaz. [PowerGetActiveScheme](https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powergetactivescheme)

`rollback-check` güncel planı özgün ve beklenen uygulanmış planla karşılaştırır. Özgün plan etkinse işlem tamamdır. Yalnız beklenen değişiklik hâlâ geçerliyse özgün GUID'ye dönüş önizlenir. Üçüncü bir plan çakışma üretir. Snapshot plan içindeki EPP/boost/AC/DC değerlerini içermez. Gerçek yazıcı ve kesinti sonrası kurtarma kabul koşulları [SAFETY.md](SAFETY.md) içindedir.
