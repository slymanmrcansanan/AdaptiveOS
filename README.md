# AdaptiveOS

AdaptiveOS'un hedefi, Windows 11'de sistem tepsisinden erişilen hafif bir masaüstü uygulamasıdır. Bugün çalışan sürüm bir komut satırı prototipidir. Terminalden CPU meşguliyetini, fiziksel belleği, AC/pil durumunu ve etkin güç planını ölçer. Grafik arayüz ileriki aşamadadır.

İlk WPF masaüstü sürümünün kapsamını, cihazdaki sonuçları ve geliştirme fazlarını tarayıcıda okuyabilirsiniz. [AdaptiveOS ne yapacak?](PROJE-KAPSAMI.html)

Geliştirmeye devam etmek için [Kanban panosunu](KANBAN.html) açın. Hazır sütunundaki ilk kart, sıradaki işi ve tamamlanma ölçütünü gösterir.

## Bu makinede hangi araçlar gerekiyor?

| İş | Gereken | Bu projedeki karşılığı |
|---|---|---|
| Kaynak kodu derlemek ve test etmek | Windows x64 üzerinde .NET 10 SDK | SDK 10.0.404 proje içinde hazır. Kök dizinde `dotnet --version` seçilen SDK'yı gösterir. |
| Derlenmiş CLI'yi çalıştırmak | .NET 10 Runtime (`Microsoft.NETCore.App`) | Sistemde kurulu. Son kullanıcının SDK yüklemesi gerekmiyor. |
| Telemetri ve snapshot kaydetmek | Yerleşik .NET JSON desteği | Telemetri standart çıktıya gider. Yalnız açıkça istenen snapshot dosyaya yazılır. Veritabanı, EF Core ve `dotnet-ef` gerekmiyor. |

Yeni bir makinede kaynak kodundan geliştirme için [global.json](global.json) ile uyumlu bir .NET 10 SDK kurulur. Proje kökünde önce yerel SDK, ardından `dotnet` kurulumundaki uyumlu SDK aranır. `dotnet-ef`, EF Core kullanan projelerde veritabanı şema geçişleri gibi işler içindir. [Microsoft SDK seçimi](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json) · [Microsoft EF Core araçları](https://learn.microsoft.com/en-us/ef/core/cli/dotnet)

## Hemen çalıştırma

Proje kökünde PowerShell açın. Bu makinedeki Release çıktısı için:

```powershell
$cli = '.\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
& $cli sample
& $cli inventory
& $cli watch 5
```

Argümansız çağrı tek örnek üretir. `watch 5` beş JSON satırından sonra biter. Sayı verilmeden başlatılan `watch`, Ctrl+C ile kapanır. Zaman damgaları UTC, bellek alanları bayt, `windowMs` milisaniye, `cpuBusyPercent` sistemin ölçüm aralığındaki meşgul zaman yüzdesidir. Bilinmeyen değerler için JSON'daki durum alanlarını kullanın.

## Geliştirirken doğrulama

```powershell
& .\tools\Test-Project.ps1
```

Betik bağımlılıkları yerel kaynaktan çözümler, Release derlemesini yapar, test programını çalıştırır ve CLI'den bir canlı örnek alır. Bir adım hata verirse orada durur. Mevcut testler özel bir konsol yürütücüsü kullanır. Başarı sayısını bu betiğin çıktısından okuyun.

Ölçüm yolunu değiştirdiğinizde süreç maliyetini ve değerlerin Windows sayaçlarıyla uyumunu ayrıca kontrol edin.

```powershell
& .\tools\Measure-Monitor.ps1 -Intervals 12
& .\tools\Compare-Telemetry.ps1 -Intervals 7
```

Derlenmiş CLI'yi taşımak için Release klasöründeki exe, DLL, deps.json ve runtimeconfig.json dosyalarını birlikte kopyalayın.

## Snapshot ve tanılama

```powershell
$shot = Join-Path $env:TEMP ('adaptiveos-' + [guid]::NewGuid() + '.json')
& $cli snapshot $shot
& $cli rollback-check $shot 381b4222-f694-41f0-9685-ff5bb260df2e
& .\tools\Probe-Capabilities.ps1
```

Örnekteki GUID yalnız karşılaştırma girdisidir. Snapshot özgün etkin planın kimliğini kaydeder. Önizleme mevcut seçimi tekrar okur ve `already-original`, `would-restore-original` ya da `conflict` üretir. Çıkış kodları başarı için 0, çalışma hatası için 1, kullanım hatası için 2, çakışma için 3, kullanıcı iptali için 130'dur. Prototip güç planı veya fan ayarı yazmaz.

## Projeyi devralma

- [AGENTS.md](AGENTS.md) çalışma kurallarını, [ARCHITECTURE.md](ARCHITECTURE.md) uygulama sınırlarını ve API kararlarını açıklar.
- [HARDWARE.md](HARDWARE.md) cihaz testlerini ve kaynak kullanımını, [SAFETY.md](SAFETY.md) geri alma koşullarını kaydeder.
- [RESEARCH.md](RESEARCH.md) kaynak incelemesini, [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) revizyona bağlı lisans kayıtlarını içerir.
- [ROADMAP.md](ROADMAP.md) açık deneyleri ve kabul koşullarını, [CHANGELOG.md](CHANGELOG.md) teslim geçmişini içerir.
