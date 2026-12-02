# AdaptiveOS

AdaptiveOS, Windows 11'de bilgisayarın o anki iş yükünü anlayıp süreçleri, güç limitlerini, GPU'yu ve Windows bileşenlerini otomatik yöneten, yaptığı her değişikliği geri alabilen bir sistem katmanıdır. Hedef yapı bir LocalSystem servisi, kullanıcı oturumunda bir tepsi agent'ı ve tanı CLI'sidir.

CLI CPU meşguliyetini, fiziksel belleği, AC/pil durumunu ve etkin güç planını ölçer. Plan kimliğinin kaydını ve geri alma önizlemesini sunar. CORE-03 aynı telemetriyi LocalSystem servisi üzerinden sunar ve Acer kabul testini bekler. Kapsam, modüller ve yapılabilirlik seviyeleri: [AdaptiveOS ne yapacak?](PROJE-KAPSAMI.html)

Geliştirmeye devam etmek için [Kanban panosunu](KANBAN.html) açın. Hazır sütunundaki ilk kart sıradaki işi ve tamamlanma ölçütünü gösterir.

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

## Servisi kurma ve kaldırma

Güvendiğiniz bir proje kopyasının kökünde 64 bit PowerShell’i yönetici olarak açın. Kurucu, uyumlu SDK ile Release çıktısı alır ve makine genelinde kurulu 64 bit .NET 10 Runtime’ı kullanır.

```powershell
& .\tools\Install-AdaptiveOS.ps1
& $cli service-status
& .\tools\Uninstall-AdaptiveOS.ps1
```

`service-status` yerel etkileşimli oturumdan çalışır. Geri alma doğrulanınca kaldırıcı servis kaydını ve kurulum klasörünü siler. Güvenli moddan çıkmak gerektiğinde yönetici olarak `& $cli service-reset-safe-mode` çalıştırın.

## Geliştirirken doğrulama

Proje kökünde `just test` çalıştırın. Mac'te Release derlemesi ve Core testleri koşar. Acer'da aynı komut Release derlemesini, Core ve Windows testlerini, canlı CLI örneğini, süreç maliyeti ölçümünü ve Windows sayaçlarıyla karşılaştırmayı çalıştırır. Betik sonunda `Acer validation passed.` görünür. Test kanıtı için `artifacts/acer-test.txt` dosyasını paylaşın. Bu kısayol için `just` 1.56 veya üstü gerekir.

Windows'ta doğrudan betiği de çalıştırabilirsiniz.

```powershell
& .\tools\Test-Project.ps1
```

Betik bağımlılıkları yerel kaynaktan çözümler, Release derlemesini yapar, önce platformdan bağımsız `AdaptiveOS.Core.Tests`, sonra gerçek Win32 çağrılarını sınayan `AdaptiveOS.Windows.Tests` programını çalıştırır ve CLI'den bir canlı örnek alır. Bir adım hata verirse orada durur. Mevcut testler özel bir konsol yürütücüsü kullanır. Başarı sayısını bu betiğin çıktısından okuyun.

Mac'te yalnız Core testleri koşar, Windows projeleri derlenir ama çalıştırılmaz:

```bash
dotnet build AdaptiveOS.sln -c Release
dotnet run --project tests/AdaptiveOS.Core.Tests -c Release --no-build
```

Ölçüm yolunu değiştirdiğinizde süreç maliyetini ve değerlerin Windows sayaçlarıyla uyumunu ayrıca kontrol edin.

```powershell
& .\tools\Measure-Monitor.ps1 -Intervals 12
& .\tools\Compare-Telemetry.ps1 -Intervals 7
```

Derlenmiş CLI'yi taşımak için Release klasöründeki exe, DLL, deps.json ve runtimeconfig.json dosyalarını birlikte kopyalayın.

### CORE-03 · Toplu Acer doğrulaması

CORE-03 değişikliklerini içeren proje kopyasında, masaüstünde oturum açan hesabın yükseltilmiş 64 bit Windows PowerShell penceresini açın. Test temiz kurulumla başlar ve geçici servisi kaldırır. Aynı komut Windows ve Core testlerini, servis yaşam döngüsünü ve telemetri ölçümlerini tek günlükte toplar.

```powershell
just test-acer
```

- Normal kurulum LocalSystem hesabı ve otomatik başlatma türüyle kaydedilir. Durum yanıtında telemetri görünür. Geçici doğrulama kurulumunda pipe ACL’si kontrol edilir ve yükseltilmemiş oturum yalnız durum okuyabilir.
- Dosya geri okunarak uygulama doğrulanır. SCM ilk çökmeden sonra yeni PID ile çalışır ve kayıt `applied` kalır. Açık geri alma dosyayı kaldırır ve kayıt `reverted` olur. Üçüncü çökmeden sonra güvenli mod aynı geri almayı otomatik yapar.
- Güvenli mod düzgün durdurma ve başlatmadan sonra kalır. Yönetici sıfırlamasının ardından bir etkin kayıtla kaldırma denenir. Sonunda SCM kaydı ve kurulum klasörü bulunmamalıdır.

Günlük `CORE-03 service validation passed.` ve `Acer validation passed.` satırlarıyla tamamlanır. Sonuç için ölçülen revizyonu ve `artifacts/acer-test.txt` dosyasını paylaşın. Hata durumunda aynı dosya başarısız adımı gösterir.

## Snapshot ve tanılama

```powershell
$shot = Join-Path $env:TEMP ('adaptiveos-' + [guid]::NewGuid() + '.json')
& $cli snapshot $shot
& $cli rollback-check $shot 381b4222-f694-41f0-9685-ff5bb260df2e
& .\tools\Probe-Capabilities.ps1
```

Örnekteki GUID yalnız karşılaştırma girdisidir. Snapshot özgün etkin planın kimliğini kaydeder. Önizleme mevcut seçimi tekrar okur ve `already-original`, `would-restore-original` ya da `conflict` üretir. Çıkış kodları başarı için 0, çalışma hatası için 1, kullanım hatası için 2, çakışma için 3, kullanıcı iptali için 130'dur. Bugünkü prototip güç planı veya fan ayarı yazmaz. Yazıcılar journal ile birlikte Faz 2'den itibaren gelir.

## Projeyi devralma

- [AGENTS.md](AGENTS.md) çalışma kurallarını, [ARCHITECTURE.md](ARCHITECTURE.md) uygulama sınırlarını ve API kararlarını açıklar.
- [HARDWARE.md](HARDWARE.md) cihaz testlerini ve kaynak kullanımını, [SAFETY.md](SAFETY.md) geri alma koşullarını kaydeder.
- [RESEARCH.md](RESEARCH.md) kaynak incelemesini, [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) revizyona bağlı lisans kayıtlarını içerir.
- [ROADMAP.md](ROADMAP.md) açık deneyleri ve kabul koşullarını, [CHANGELOG.md](CHANGELOG.md) teslim geçmişini içerir.

## Lisans

AdaptiveOS, GNU General Public License v3.0 veya sonraki bir sürümle lisanslanır (GPL-3.0-or-later). Tam metin: [LICENSE](LICENSE). Üçüncü taraf kaynakları ve kod alma kuralları: [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md).
