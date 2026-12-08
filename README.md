# AdaptiveOS

AdaptiveOS, Windows 11'de bilgisayarın o anki iş yükünü anlayıp süreçleri, güç limitlerini, GPU'yu ve Windows bileşenlerini otomatik yöneten, yaptığı her değişikliği geri alabilen bir sistem katmanıdır. Hedef yapı bir LocalSystem servisi, kullanıcı oturumunda bir tepsi agent'ı ve tanı CLI'sidir.

CLI CPU meşguliyetini, fiziksel belleği, AC/pil durumunu ve etkin güç planını ölçer. Plan kimliğinin kaydını ve geri alma önizlemesini sunar. LocalSystem servisi en son telemetriyi sunar. Tepsi agent’ı masaüstü olaylarını servise iletir ve panik geri alma sağlar. Servis ve tepsi agent’ı Acer’da doğrulandı. Kapsam, modüller ve yapılabilirlik seviyeleri: [AdaptiveOS ne yapacak?](PROJE-KAPSAMI.html)

Geliştirmeye devam etmek için önce Devam ediyor sütununu, ardından Hazır sütunundaki ilk kartı kontrol edin. [Kanban panosu](KANBAN.html)

## Yüklü uygulamalar

Tepsi simgesine sağ tıklayıp **Yüklü uygulamalar…** seçeneğini aç. Programlar ve Özellikler’deki masaüstü programları ile bu hesabın paketli uygulamaları birlikte listelenir. Ad, yayıncı veya paket ailesiyle arayabilirsin. Başlat girdisi olmayan diğer paketleri, çalışma zamanlarını ve sistem bileşenlerini görmek için **Diğer paketler ve bileşenler** filtresini seç.

- **Masaüstü programları** görünümünde programı işaretleyip **Seçilenleri kaldır** düğmesine bas. Onay ekranında yeniden kurulum kaynağını kontrol et. Programın kayıtlı sitesi varsa alan dolu gelir. Diğer durumlarda kurulum dosyasını, siteyi veya oyun kitaplığını yazabilirsin. AdaptiveOS programın kendi kaldırıcısını başlatır. Sihirbaz açılırsa tamamla ve **Yenile** ile sonucu kontrol et. Makine genelinde kurulan bir programın kaldırılması diğer kullanıcıları da etkileyebilir.
- **Uygulamalarda göster** paketli uygulamayı Windows’un Uygulamalar klasöründe seçer. Sağ tıklayarak Windows’un o uygulama için sunduğu işlemleri görebilirsin.
- **AdaptiveOS ile kaldırılabilenler** filtresinde desteklenen masaüstü kaldırıcıları ve katalogdaki uygun Store uygulamaları birlikte görünür. Store uygulaması seçili hesaptan kaldırılır. **Store** düğmesi yeniden kurulum sayfasını açar. Toplu seçimde bir masaüstü kaldırıcısı sonuçlanmayı bekliyorsa kalan seçimler korunur. Sistem geri yükleme noktası oluşturulamazsa devam etmek için tekrar onay istenir. Yerel uygulama verileri kaldırmada silinebilir.

Windows’ta yaptığın bir işlemden sonra **Yenile** ile güncel kayıtları oku. Salt okunur envanteri Windows PowerShell 5.1 ile almak için `powershell.exe -NoProfile -File .\src\AdaptiveOS.Agent\Debloat.ps1` çalıştır.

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
& $cli anti-cheat-status
& $cli cpu-sets
& $cli watch 5
```

Argümansız çağrı tek örnek üretir. `watch 5` beş JSON satırından sonra biter. Sayı verilmeden başlatılan `watch`, Ctrl+C ile kapanır. Zaman damgaları UTC, bellek alanları bayt, `windowMs` milisaniye, `cpuBusyPercent` sistemin ölçüm aralığındaki meşgul zaman yüzdesidir. Bilinmeyen değerler için JSON'daki durum alanlarını kullanın.

### Hangi süreç CPU veya G/Ç kullanıyor?

Acer’da aşağıdaki PowerShell komutu yaklaşık bir saniyelik ölçümde en çok CPU kullanan 10 süreci gösterir. Yukarıdaki `$cli` yolunu kullanır.

```powershell
$sample = & $cli process-sample | ConvertFrom-Json
$sample.processes | Select-Object -First 10 pid, name, cpuMs, percentOfOneLogicalCpu, ioReadBytes, ioWriteBytes
```

`cpuMs` ölçüm aralığında kullanılan toplam işlemci süresidir. Bir mantıksal işlemciyi pencerenin tamamında meşgul etmek %100’e karşılık gelir. G/Ç alanları süreç adına okunan ve yazılan baytları kapsar. Dosya, ağ ve aygıt işlemleri bu sayaçlara dahildir. İkinci okumada yeni görülen süreç `no-baseline` ve boş farklarla döner. [Windows G/Ç sayaçları](https://learn.microsoft.com/en-us/previous-versions/aa394323(v=vs.85))

Windows 11 22H2 ve üzerinde yükseltilmiş PowerShell’de `& $cli process-events 10` komutu on saniye boyunca süreç olaylarını JSONL olarak verir. İlk satır etkin süreç listesidir. `start` ve `stop` kayıtları PID ile oluşturulma zamanını birlikte taşır. `reason=loss` içeren yeni bir `snapshot` geldiğinde tüketici eski listeyi bu listeyle değiştirir. Süre verilmezse Ctrl+C ile durur. [Acer doğrulama adımı](HARDWARE.md#proc-01--etw-cihaz-kontrolü--2026-12-03)

Fan sesinin arttığı sırada süreç yükünü kaydetmek için aşağıdaki komut bir dakika boyunca yaklaşık beş saniyelik 12 pencere toplar. Her JSON satırında UTC bitiş zamanı ve gerçek pencere süresi bulunur. Sayı verilmezse izleme Ctrl+C ile durur.

```powershell
$history = Join-Path .\artifacts ("process-watch-{0:yyyyMMdd-HHmmss}.jsonl" -f (Get-Date))
& $cli process-watch 12 | Set-Content -Encoding UTF8 $history
Get-Content $history | ForEach-Object {
    $window = $_ | ConvertFrom-Json
    $window.processes | Select-Object -First 3 @{n='utc';e={$window.utc}},name,pid,cpuMs,ioReadBytes,ioWriteBytes
}
```

## Servisi ve agent’ı kurma ve kaldırma

**Otomatik derleme kısma.** Tepsi menüsünde **Otomatik derleme kısma → Aç** seçeneği, aynı oturumdaki doğrulanmış arka plan derleme işçilerini izler. Yaklaşık 15 saniyelik bir ölçümde makine CPU’su en az %75 ve bir işçinin kullanımı bir mantıksal CPU’nun en az %65’i ise servis o işçinin önceliğini `Normal` değerinden `BelowNormal` değerine indirir. Makine %55’in veya işçi %20’nin altına indiğinde servis işçinin özgün önceliğini geri yükler. İşçi ön plana geçtiğinde Agent bildirimiyle geri alma başlar.

Yükseltilmiş PowerShell’de `& $cli build-throttle` durumu, son ölçülen CPU yüzdesini ve kısılan işçi sayısını gösterir. `& $cli build-throttle on` açar, `& $cli build-throttle off` kapatıp otomatik ayarları geri alır. Seçim yeniden başlatmalar arasında saklanır. **Servis değişikliklerini geri al** otomasyonu da kapatır.

Kurulu sürümle karşılaştırmayı yeniden yapmak için yükseltilmiş 64 bit Windows PowerShell’de `& .\tools\Compare-BuildThrottle.ps1` çalıştırın. Betik aynı varlık listesini kapalı, açık, açık ve kapalı sırasıyla derler. Her koşuda oluşan kaynak dosyasının SHA-256 değerini karşılaştırır. Her koşuda Windows’tan işçinin önceliğini ve EcoQoS değerini okur. Açık koşularda önceliğin düştüğünü ve derlemeden sonraki 35 saniyelik boşta bekleyişte geri geldiğini doğrular. Her iki kipte de EcoQoS’un bütün örneklerde başlangıç değerinde olmasını denetler. Bu bekleme derleme süresine dahil edilmez. Sonuçlar ve ham örnekler `artifacts/proc-03-*/` altında tutulur. Deney sonunda başlangıçtaki aç/kapa tercihi geri yüklenir.

Normal kurulumun sonunda **Süreç yükü geçmişi** penceresi açılır. İlk 15 saniyelik ölçüm hazır olduğunda tablo dolar. Daha sonra saat yanındaki AdaptiveOS simgesine çift tıklayarak pencereyi tekrar açabilirsiniz. Sonraki oturum açılışlarında Agent tepside başlar.

Kurulu Agent’ın tepsi menüsünde **Süreç yükü geçmişi** son 60 ölçümü listeler. Bir zamanı seçerek o pencerede CPU kullanan ilk beş ve G/Ç yapan ilk beş sürecin birleşimini inceleyin. **Yenile** yeni zamanları getirir. Servis geçmişi yaklaşık 15 dakika boyunca bellekte tutar. Servis yeniden başlayınca yeni geçmiş başlar. Makine genelindeki geçmiş için yükseltilmiş oturum gerekir.

```powershell
$index = & $cli process-history | ConvertFrom-Json
if ($index.history.Count) { & $cli process-history $index.history[0].id }
```

Kurulu Agent ve servisle, aynı masaüstü oturumunda yükseltilmiş PowerShell’den `& $cli process-candidates` çalıştırın. `candidates.processes`, son ölçümde CPU kullanmış ve hâlâ çalışan arka plan derleme işçilerinden en çok CPU kullanan 10’unu gösterir. İlk sürüm MSBuild, VBCSCompiler, csc ve vbc yürütülebilirlerini tanır. Önizleme salt okunurdur.

Boş liste ölçümün tamamlandığını ve uygun işçi bulunmadığını gösterir. `sample-unavailable` alırsanız yeni 15 saniyelik ölçümü bekleyin. `foreground-unavailable` durumunda aynı oturumda `& $cli session-status` ile Agent’ın ön plan bildirimini kontrol edin.

**Bir derleme işçisinin önceliğini düşürmek için** listeden PID’sini seçin. Aşağıdaki komutlar aynı oturumda yükseltilmiş PowerShell ile çalışır.

```powershell
$workers = (& $cli process-candidates | ConvertFrom-Json).candidates.processes
$workers | Format-Table pid, name, cpuMs, startedUtc
$chosenPid = [int](Read-Host 'Listeden işçi PID’si')
$worker = $workers | Where-Object pid -eq $chosenPid
if ($null -ne $worker) {
    $created = ([DateTimeOffset]$worker.startedUtc).ToFileTime()
    & $cli process-lower-priority $worker.pid $created
}
```

Servis isteği geldiğinde aday listesini tekrar hesaplar. Yazım Windows’un .NET Framework dizinlerindeki MSBuild, csc ve vbc ile 64 bit Program Files altındaki standart .NET SDK sürüm dizinlerinin derleme işçilerine açıktır. Projeye özel SDK’daki işçiler önizlemede görünür ve yazım isteğinde `worker-image-unverified` döndürür. Başarılı yanıtta `workerPriority.priorityClass` değeri `BelowNormal` olur. Servis önceliği değiştirdiğinde journal kaydının kimliğini de döndürür. Başlangıç önceliği zaten `BelowNormal` ise yeni kayıt açılmaz. `& $cli restore-all` bütün etkin değişiklikleri journal üzerinden geri alır.

Güvendiğiniz bir proje kopyasının kökünde 64 bit PowerShell’i yönetici olarak açın. Kurucu uyumlu SDK ile Release çıktısı alır. Servis için makine genelinde 64 bit .NET 10 Runtime, WPF agent’ı için 64 bit .NET 10 Desktop Runtime gerekir. Kurulum hesabı masaüstünde oturum açmış olmalıdır. Yalnız servis kurulumu için `-ServiceOnly` kullanın.

```powershell
& .\tools\Install-AdaptiveOS.ps1
& $cli service-status
& $cli session-status
& .\tools\Uninstall-AdaptiveOS.ps1
```

`service-status` ve `session-status` yerel etkileşimli oturumdan çalışır. Geri alma doğrulanınca kaldırıcı görevi, servis kaydını ve kurulum klasörünü siler. Acil geri alma için **Ctrl+Alt+Shift+R**, tepsi menüsündeki **Servis değişikliklerini geri al** veya yükseltilmiş PowerShell’de `& $cli restore-all` kullanılır. Güvenli moddan çıkış komutu `& $cli service-reset-safe-mode` şeklindedir.

## Geliştirirken doğrulama

Proje kökünde `just test` çalıştırın. Mac'te Release derlemesi ve Core testleri koşar. Acer’da Türkçe menü açılır. **Enter** cihaz ölçümlerini de çalıştırır. **1 + Enter** yalnız otomatik kontrolleri, süreç maliyeti ölçümünü ve Windows sayaç karşılaştırmasını çalıştırır. Terminal girdisi veya çıktısı yönlendirilmişse otomatik kontroller seçilir. Günlük `artifacts/acer-test.txt` dosyasına yazılır. Bu kısayol için `just` 1.56 veya üstü gerekir.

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

### F2 · Acer telemetri oturumu

Adaptör takılıyken Acer’da proje kökünden `just test` çalıştırın ve menüde **Enter** tuşuna basın. Otomatik kontrollerden sonra sarı istemler adaptörü ne zaman çıkarıp takacağınızı ve bilgisayarı ne zaman uyutacağınızı söyler. Boşta ölçüm sırasında bir sonraki istemi bekleyin.

Yalnız priz geçişini ve pilde boşta koşuyu ölçmek için adaptör takılı başlatıp menüde **2 + Enter** seçin. Boşta ölçüm yaklaşık altı dakika sürer.

Sonuç özetinde F2-01 için **Geçti**, F2-02 için **Kayıt alındı, incelenecek** ve her iki F2-03 koşulu için **Ölçüm alındı** beklenir. Bir adım ölçülemezse **Tekrar gerekli** olarak görünür ve diğer adımlar devam eder. Uyku kaydında ilk uyanış örneği ve izleme aralığı günlükten kontrol edilir.

`artifacts/acer-test.txt` dosyasını paylaşın. Windows pil simgesi değiştiği halde F2-01 süreyi doldurursa bunu da belirtin. Yalnız priz geçişini yeniden ölçmek için mevcut Release çıktısıyla `& .\tools\Test-PowerTransitions.ps1` çalıştırabilirsiniz.

### CORE-03 ve CORE-04 · Toplu Acer doğrulaması

İki kartın değişikliklerini içeren proje kopyasında, masaüstünde oturum açan hesabın yükseltilmiş 64 bit Windows PowerShell penceresini açın. Test temiz kurulumla başlar ve geçici servisi kaldırır. Aynı komut Windows ve Core testlerini, servis yaşam döngüsünü, agent denemelerini ve telemetri ölçümlerini tek günlükte toplar.

```powershell
just test-acer
```

- Normal kurulum LocalSystem hesabı ve otomatik başlatma türüyle kaydedilir. Durum yanıtında telemetri görünür. Geçici doğrulama kurulumunda pipe ACL’si kontrol edilir ve yükseltilmemiş oturum yalnız durum okuyabilir.
- Dosya geri okunarak uygulama doğrulanır. SCM ilk çökmeden sonra yeni PID ile çalışır ve kayıt `applied` kalır. Açık geri alma dosyayı kaldırır ve kayıt `reverted` olur. Üçüncü çökmeden sonra güvenli mod aynı geri almayı otomatik yapar.
- Güvenli mod düzgün durdurma ve başlatmadan sonra kalır. Yönetici sıfırlamasının ardından bir etkin kayıtla kaldırma denenir. Sonunda SCM kaydı ve kurulum klasörü bulunmamalıdır.

- Agent denemesi oturum açılışı görevinin ayarlarını ve izinlerini, ilk masaüstü örneğini, fiziksel kısayolun kaydedilmesini ve kaldırmayı kontrol eder. CLI ve Agent’ın `WM_HOTKEY` işleyicisi aynı sahte eyleyiciyi geri alır. Her iki geri almada journal ve test dosyası okunur.

Otomatik koşunun beklenen satırları `CORE-03 service validation passed.`, `CORE-04 automated agent validation passed.` ve `Acer validation passed.` şeklindedir. Hata durumunda `artifacts/acer-test.txt` başarısız adımı gösterir.

CORE-03 tamamlandıysa ve Release CLI çıktısı hazırsa, Agent otomatik kontrolünü ayrı koşup sonucu saklayabilirsiniz.

```powershell
New-Item -ItemType Directory -Path '.\artifacts' -Force | Out-Null
git rev-parse HEAD | Set-Content .\artifacts\acer-agent-test.txt
& .\tools\Test-Agent.ps1 *>> .\artifacts\acer-agent-test.txt
Get-Content .\artifacts\acer-agent-test.txt
```

#### CORE-04 · Masaüstü gözlemi

Aynı Acer oturumunda aşağıdaki koşuyu başlatın. İş yürürken iki uygulama arasında geçiş yapın. Tarayıcıda F11 ile tam ekrana girip çıkın. Ekran kilidini ayrıca gözlemlemek isterseniz kayıt sırasında kilitleyin, birkaç saniye sonra kilidi açın.

```powershell
$cli = (Resolve-Path '.\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe').Path
Start-Transcript -Path '.\artifacts\acer-agent-desktop.txt'
git rev-parse HEAD
$installed = $false
try {
    & .\tools\Install-AdaptiveOS.ps1 -Validation
    $installed = $true
    $probe = Start-Job -ArgumentList $cli -ScriptBlock {
        param($exe)
        1..30 | ForEach-Object {
            & $exe session-status
            Start-Sleep -Seconds 1
        }
    }
    Receive-Job $probe -Wait -AutoRemoveJob
    & $cli service-validation apply
    Read-Host 'Ctrl+Alt+Shift+R tuşlarına basın ve ardından Enter tuşuna basın'
    & $cli service-status
}
finally {
    if ($installed) { & .\tools\Uninstall-AdaptiveOS.ps1 }
    Stop-Transcript
}
```

Geçişlerde `foregroundProcessId` ve `observedUtc` değişir. F11 sırasında `fullScreen` açılır ve kapanır. Kilit gözleminde PID 0 ve `presence` 1 beklenir. Panik kısayolundan sonra `activeEntries` 0 ve `validationApplied` false olmalıdır. Revizyonu ve `artifacts/acer-agent-desktop.txt` dosyasını paylaşın. Otomatik koşu için kullandığınız komutun günlüğünü ekleyin (`artifacts/acer-test.txt` veya `artifacts/acer-agent-test.txt`).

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
