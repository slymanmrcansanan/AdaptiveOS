# AdaptiveOS

[English quick start](README.en.md)

AdaptiveOS, Windows 11'de hangi süreçlerin CPU ve G/Ç yükü oluşturduğunu gösteren ve seçtiğiniz sistem değişikliklerini kayda alan açık kaynaklı bir masaüstü aracıdır. Örneğin fan sesi arttığında tepsiden son dakikaların yük geçmişine bakabilir, başka bir zaman diliminde hangi uygulamanın öne çıktığını görebilirsiniz. **Yüklü uygulamalar** penceresinden masaüstü programının kendi kaldırıcısını başlatabilir veya desteklenen Store uygulamalarını hesabınızdan kaldırabilirsiniz.

Proje geliştirme aşamasında. GitHub'daki dağıtım kaynak kodundan derlenir. Referans cihaz Acer Aspire A715-42G, doğrulanan ortam Windows 11 Pro x64. Diğer cihazlarda işlev ve ölçümler Windows sürümüne, sürücülere ve yetkilere bağlıdır. Sessiz güç profilleri, sıcaklık/fan kontrolü, dGPU uyku yönetimi ve genel senaryo motoru yol haritasındadır. [Cihaz ölçümleri](HARDWARE.md) · [Yol haritası](ROADMAP.md)

## İlk ölçüm

Önce normal kullanıcı olarak CLI'yi deneyebilirsiniz. Bu adımda servis kurulumu gerekmez. Kaynaktan derlemek için Git ve kararlı **.NET 10 x64 SDK** gerekir. `global.json`, 10.0.400 tabanını ve aynı ana/alt sürümde uygun daha yeni özellik bandını kabul eder. Acer'da kullanılan 10.0.404 bir örnektir. SDK'yı Microsoft'tan edinebilirsiniz. [SDK seçimi](global.json) · [.NET 10 indirmeleri](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

Windows'ta PowerShell açın. Kaynak kodu zaten indirdiyseniz ilk iki satırı atlayıp depo kökünde devam edin.

```powershell
git clone https://github.com/slymanmrcansanan/AdaptiveOS.git
cd AdaptiveOS
dotnet --version
dotnet build AdaptiveOS.sln -c Release
$cli = '.\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
& $cli sample
```

Başarılı ölçüm tek JSON satırı üretir. `utc` gözlem zamanını, `cpuBusyPercent` ölçüm penceresindeki CPU kullanımını, `availablePhysicalBytes` kullanılabilir belleği gösterir. `& $cli watch 5` beş örnek alır. `& $cli --help` elinizdeki revizyonun komutlarını listeler.

## Servis ve tepsi uygulaması

Kalıcı kurulum için etkileşimli masaüstünde kullandığınız hesapla **yönetici olarak 64 bit Windows PowerShell** açın ve güvenilir kaynak kopyasının köküne geçin. Kurucu kaynak kodu derlediği için SDK'ya, kurulan uygulamalar da makine genelindeki .NET 10 x64 çalışma zamanlarına ihtiyaç duyar. Aşağıdaki ilk komutun çıktısında `Microsoft.NETCore.App 10.x` ve tepsi için `Microsoft.WindowsDesktop.App 10.x` bulunmalıdır.

```powershell
& "$env:ProgramFiles\dotnet\dotnet.exe" --list-runtimes
& .\tools\Install-AdaptiveOS.ps1
Get-Service -Name AdaptiveOS
Get-ScheduledTask -TaskName 'AdaptiveOS Agent'
```

Servis `Running` durumuna geçer. Kurucu `%ProgramFiles%\AdaptiveOS` altına yazar, `AdaptiveOS` servisini **LocalSystem** olarak başlatır ve kurulum hesabı için oturum açılışında çalışan yüksek yetkili tepsi görevini kaydeder. Yalnız servisi kurmak için kurucuya `-ServiceOnly` verin. [Kurulum betiği](tools/Install-AdaptiveOS.ps1) · [Yetkiler ve tutulan veriler](SECURITY.md)

| Yapmak istediğiniz | Nereden başlarsınız? |
|---|---|
| Son dakikalarda yük oluşturan süreci bulmak | Tepsi → **Süreç yükü geçmişi**. Listeden bir ölçüm zamanı seçin. |
| Bir uygulamayı kaldırmak | Tepsi simgesine çift tıklayın. Satırı seçip **Kaldır** düğmesine basın. Kaldırma engeli ve işlem sonucu aynı pencerede görünür. |
| Servisin yaptığı ayar değişikliklerini geri almak | Tepsiden **Servis değişikliklerini geri al**, `Ctrl+Alt+Shift+R` veya yükseltilmiş CLI'de `restore-all`. |
| Otomatik derleme kısmasını denemek | Kullandığınız revizyonun `--help` çıktısında `build-throttle` varsa tepsi menüsünden açabilirsiniz. Ölçüm koşulları ve geri dönüş eşikleri kullanım rehberinde yer alır. |

Listede görünen program sayısı makineye göre değişir. Masaüstü kaldırıcısı başka hesapları da etkileyebilir. Kaldırma kaydındaki kaynak, uygulamayı yeniden kurmaya yarar. Yerel veya eşitlenmemiş verilerin kurtarılması için uygulamanın kendi yedeği gerekir. [Kullanım, güncelleme, kaldırma ve sorun giderme](docs/KULLANIM.md)

## Geliştirme ve katkı

Windows'ta `.\tools\Test-Project.ps1` Release derlemesini, Core ve Windows testlerini, yapay kaldırma testlerini ve bir CLI ölçümünü çalıştırır. macOS'ta `just test` veya katkı rehberindeki `dotnet` komutlarıyla Core testlerini çalıştırabilirsiniz. Donanım deneylerinin sonuçlarında cihaz modeli ve test edilen revizyon birlikte kaydedilir.

| Belge | İçerik |
|---|---|
| [Katkı rehberi](CONTRIBUTING.md) | Yerel geliştirme, test seçimi, hata bildirimi ve pull request |
| [Güvenlik politikası](SECURITY.md) | Özel bildirim, yetki sınırları ve günlüklerin gizliliği |
| [Cihaz testleri](docs/ACER-DOGRULAMA.md) ve [sonuçlar](HARDWARE.md) | Pil, güç, uyku, servis ve masaüstü doğrulaması |
| [Mimari](ARCHITECTURE.md) ve [güvenlik kuralları](SAFETY.md) | Bileşenler, işlem günlüğü ve geri alma |
| [Kanban](KANBAN.html), [yol haritası](ROADMAP.md) ve [değişiklik günlüğü](CHANGELOG.md) | Açık işler, kabul koşulları ve tamamlanan değişiklikler |

## Lisans

AdaptiveOS, GNU Genel Kamu Lisansı'nın 3. sürümü veya tercihinize göre daha sonraki bir sürümü altında yayımlanır (`GPL-3.0-or-later`). Lisans metni ve üçüncü taraf bildirimleri depoda yer alır. [LICENSE](LICENSE) · [Üçüncü taraf kaynakları](THIRD_PARTY_LICENSES.md)
