<!-- SPDX-License-Identifier: GPL-3.0-or-later -->
# Kullanım ve kurtarma

Komut örnekleri Windows PowerShell içindir. Önce [README'deki derlemeyi](../README.md) tamamlayın. Her yeni PowerShell penceresinde kaynak deponun köküne geçin ve CLI yolunu tanımlayın.

```powershell
$cli = '.\src\AdaptiveOS.Cli\bin\Release\net10.0-windows\AdaptiveOS.Cli.exe'
& $cli --help
```

## Kurulumu kontrol etme

```powershell
Get-Service -Name AdaptiveOS
& $cli service-status
& $cli session-status
```

Servis kurulduğunda ilk komut `Running` gösterir. `service-status` son telemetriyi ve journal durumunu, `session-status` geçerli oturumdaki Agent gözlemini verir. Oturum bilgisi yoksa aynı masaüstü hesabında tepsi simgesini ve `Get-ScheduledTask -TaskName 'AdaptiveOS Agent'` çıktısını kontrol edin. `-ServiceOnly` kurulumunda masaüstü görevi oluşturulmaz. Servis kurmadan `sample`, `inventory`, `watch` ve `process-sample` kullanılabilir.

## Yüklü uygulamalar

Tepsi simgesine çift tıklayın. **Yüklü uygulamalar** penceresi zaten açıksa öne gelir. Programlar ve Özellikler’deki masaüstü programları ile bu hesabın paketli uygulamaları birlikte listelenir. Ad, yayıncı veya paket ailesiyle arayabilirsiniz. Başlat girdisi olmayan diğer paketleri, çalışma zamanlarını ve sistem bileşenlerini görmek için **Diğer paketler ve bileşenler** filtresini seçin.

- Bir satırı seçin. Altında kaldırma yöntemi veya işlemi engelleyen neden görünür. **Kaldır** düğmesi uygun kayıtlarda etkinleşir. Ctrl ya da Shift ile birden fazla satır seçebilirsiniz. Arama veya filtreyle gizlenen satırlar seçimden çıkar.
- Masaüstü programı için onay ekranında yeniden kurulum kaynağını kontrol edin. Kayıtlı kaynak yoksa kurulum dosyasını, siteyi veya oyun kitaplığını yazın. Yayıncının sihirbazından bu pencereye döndüğünüzde AdaptiveOS bekleyen sonucu Windows kayıtlarından tekrar okur. **Yenile** ile kendiniz de kontrol edebilirsiniz. **Kaldırma sonuçları** bölümünde uygulama adı, sonuç ve yeniden kurulum kaynağı pencere açık kaldığı sürece görünür. Makine geneline kurulan programlar diğer hesapları da etkileyebilir.
- **Uygulamalarda göster** paketli uygulamayı Windows’un Uygulamalar klasöründe seçer. Sağ tıklayarak Windows’un o uygulama için sunduğu işlemleri görebilirsiniz.
- **AdaptiveOS ile kaldırılabilenler** filtresinde desteklenen masaüstü kaldırıcıları ve katalogdaki uygun Store uygulamaları birlikte görünür. Store uygulaması seçili hesaptan kaldırılır. **Store** düğmesi yeniden kurulum sayfasını açar. Toplu seçimde bir masaüstü kaldırıcısı sonuçlanmayı bekliyorsa kalan seçimler korunur. Sistem geri yükleme noktası oluşturulamazsa devam etmek için tekrar onay istenir. Yerel uygulama verileri kaldırmada silinebilir.

Windows’ta yaptığınız bir işlemden sonra **Yenile** ile güncel kayıtları okuyun. Windows arayüzünde Türkçe ve İngilizce kaldırma eylemi adları tanınır. Bir bileşenin listede görünmesi kaldırılmaya uygun olduğunu göstermez. Salt okunur envanteri Windows PowerShell 5.1 ile almak için `powershell.exe -NoProfile -File .\src\AdaptiveOS.Agent\Debloat.ps1` çalıştırın.

## Hangi süreç CPU veya G/Ç kullanıyor?

Acer’da aşağıdaki PowerShell komutu yaklaşık bir saniyelik ölçümde en çok CPU kullanan 10 süreci gösterir. Yukarıdaki `$cli` yolunu kullanır.

```powershell
$sample = & $cli process-sample | ConvertFrom-Json
$sample.processes | Select-Object -First 10 pid, name, cpuMs, percentOfOneLogicalCpu, ioReadBytes, ioWriteBytes
```

`cpuMs` ölçüm aralığında kullanılan toplam işlemci süresidir. Bir mantıksal işlemciyi pencerenin tamamında meşgul etmek %100’e karşılık gelir. G/Ç alanları süreç adına okunan ve yazılan baytları kapsar. Dosya, ağ ve aygıt işlemleri bu sayaçlara dahildir. İkinci okumada yeni görülen süreç `no-baseline` ve boş farklarla döner. [Windows G/Ç sayaçları](https://learn.microsoft.com/en-us/previous-versions/aa394323(v=vs.85))

Windows 11 22H2 ve üzerinde yükseltilmiş PowerShell’de `& $cli process-events 10` komutu on saniye boyunca süreç olaylarını JSONL olarak verir. İlk satır etkin süreç listesidir. `start` ve `stop` kayıtları PID ile oluşturulma zamanını birlikte taşır. `reason=loss` içeren yeni bir `snapshot` geldiğinde tüketici eski listeyi bu listeyle değiştirir. Süre verilmezse Ctrl+C ile durur. [Acer doğrulama adımı](../HARDWARE.md#proc-01--etw-cihaz-kontrolü--2026-12-03)

Fan sesinin arttığı sırada süreç yükünü kaydetmek için aşağıdaki komut bir dakika boyunca yaklaşık beş saniyelik 12 pencere toplar. Her JSON satırında UTC bitiş zamanı ve gerçek pencere süresi bulunur. Sayı verilmezse izleme Ctrl+C ile durur.

```powershell
New-Item -ItemType Directory -Path .\artifacts -Force | Out-Null
$history = Join-Path .\artifacts ("process-watch-{0:yyyyMMdd-HHmmss}.jsonl" -f (Get-Date))
& $cli process-watch 12 | Set-Content -Encoding UTF8 $history
Get-Content $history | ForEach-Object {
    $window = $_ | ConvertFrom-Json
    $window.processes | Select-Object -First 3 @{n='utc';e={$window.utc}},name,pid,cpuMs,ioReadBytes,ioWriteBytes
}
```

## Tepsiden süreç geçmişi

Kurulu Agent’ın tepsi menüsünde **Süreç yükü geçmişi** son 60 ölçümü listeler. Bir zamanı seçerek o pencerede CPU kullanan ilk beş ve G/Ç yapan ilk beş sürecin birleşimini inceleyin. **Yenile** yeni zamanları getirir. Servis geçmişi yaklaşık 15 dakika boyunca bellekte tutar. Servis yeniden başlayınca yeni geçmiş başlar. Makine genelindeki geçmiş için yükseltilmiş oturum gerekir.

```powershell
$index = & $cli process-history | ConvertFrom-Json
if ($index.history.Count) { & $cli process-history $index.history[0].id }
```

## Derleme işçisi yönetimi

Bu bölüm, `--help` çıktısında `build-throttle` ve `process-candidates` görünen geliştirme revizyonları içindir. Temiz kurulumda otomatik kısma kapalı başlar. İlk derleme ölçümlerinin koşulları ve sınırları cihaz kaydında yer alır. [Acer ölçümleri](../HARDWARE.md)

Tepsi menüsünde **Otomatik derleme kısma → Aç** seçeneği, aynı oturumdaki doğrulanmış arka plan derleme işçilerini izler. Yaklaşık 15 saniyelik bir ölçümde makine CPU’su en az %75 ve bir işçinin kullanımı bir mantıksal CPU’nun en az %65’i ise servis o işçinin önceliğini `Normal` değerinden `BelowNormal` değerine indirir. Makine %55’in veya işçi %20’nin altına indiğinde servis işçinin özgün önceliğini geri yükler. İşçi ön plana geçtiğinde Agent bildirimiyle geri alma başlar.

Yükseltilmiş PowerShell’de `& $cli build-throttle` durumu, son ölçülen CPU yüzdesini ve kısılan işçi sayısını gösterir. `& $cli build-throttle on` açar, `& $cli build-throttle off` kapatıp otomatik ayarları geri alır. Seçim yeniden başlatmalar arasında saklanır. **Servis değişikliklerini geri al** otomasyonu da kapatır.

Kurulu sürümle karşılaştırmayı yeniden yapmak için yükseltilmiş 64 bit Windows PowerShell’de `& .\tools\Compare-BuildThrottle.ps1` çalıştırın. Betik aynı varlık listesini kapalı, açık, açık ve kapalı sırasıyla derler. Her koşuda oluşan kaynak dosyasının SHA-256 değerini karşılaştırır. Her koşuda Windows’tan işçinin önceliğini ve EcoQoS değerini okur. Açık koşularda önceliğin düştüğünü ve derlemeden sonraki 35 saniyelik boşta bekleyişte geri geldiğini doğrular. Her iki kipte de EcoQoS’un bütün örneklerde başlangıç değerinde olmasını denetler. Bu bekleme derleme süresine dahil edilmez. Sonuçlar ve ham örnekler `artifacts/proc-03-*/` altında tutulur. Deney sonunda başlangıçtaki aç/kapa tercihi geri yüklenir.

Kurulu Agent ve servisle, aynı masaüstü oturumunda yükseltilmiş PowerShell’den `& $cli process-candidates` çalıştırın. `candidates.processes`, son ölçümde CPU kullanmış ve hâlâ çalışan arka plan derleme işçilerinden en çok CPU kullanan 10’unu gösterir. İlk sürüm MSBuild, VBCSCompiler, csc ve vbc yürütülebilirlerini tanır. Önizleme salt okunurdur.

Boş liste ölçümün tamamlandığını ve uygun işçi bulunmadığını gösterir. `sample-unavailable` alırsanız yeni 15 saniyelik ölçümü bekleyin. `foreground-unavailable` durumunda aynı oturumda `& $cli session-status` ile Agent’ın ön plan bildirimini kontrol edin.

**Bir derleme işçisinin önceliğini düşürmek için** listeden PID’sini seçin. Aşağıdaki komutlar aynı oturumda yükseltilmiş PowerShell ile çalışır.

```powershell
$workers = (& $cli process-candidates | ConvertFrom-Json).candidates.processes
$workers | Format-Table pid, name, cpuMs, startedUtc
$chosenPid = [int](Read-Host 'Listedeki işçinin PID değerini girin')
$worker = $workers | Where-Object pid -eq $chosenPid
if ($null -ne $worker) {
    $created = ([DateTimeOffset]$worker.startedUtc).ToFileTime()
    & $cli process-lower-priority $worker.pid $created
}
```

Servis isteği geldiğinde aday listesini tekrar hesaplar. Yazım Windows’un .NET Framework dizinlerindeki MSBuild, csc ve vbc ile 64 bit Program Files altındaki standart .NET SDK sürüm dizinlerinin derleme işçilerine açıktır. Projeye özel SDK’daki işçiler önizlemede görünür ve yazım isteğinde `worker-image-unverified` döndürür. Başarılı yanıtta `workerPriority.priorityClass` değeri `BelowNormal` olur. Servis önceliği değiştirdiğinde journal kaydının kimliğini de döndürür. Başlangıç önceliği zaten `BelowNormal` ise yeni kayıt açılmaz. `& $cli restore-all` bütün etkin değişiklikleri journal üzerinden geri alır.

## Snapshot ve tanılama

```powershell
$shot = Join-Path $env:TEMP ('adaptiveos-' + [guid]::NewGuid() + '.json')
& $cli snapshot $shot
& $cli rollback-check $shot 381b4222-f694-41f0-9685-ff5bb260df2e
& .\tools\Probe-Capabilities.ps1
```

Örnekteki GUID yalnız karşılaştırma girdisidir. Snapshot özgün etkin planın kimliğini kaydeder. Önizleme mevcut seçimi tekrar okur ve `already-original`, `would-restore-original` ya da `conflict` üretir. Çıkış kodları başarı için 0, çalışma hatası için 1, kullanım hatası için 2, çakışma için 3, kullanıcı iptali için 130'dur. Bu önizleme güç planını değiştirmez.

## Panik geri alma

Tepsideki **Servis değişikliklerini geri al** seçeneği, `Ctrl+Alt+Shift+R` ve aşağıdaki yönetici komutu aynı servis işlemine gider.

```powershell
& $cli restore-all
& $cli service-status
```

Servis etkin kayıtları ters sırada geri alır ve sonucu okur. `restore-conflict` veya çıkış kodu 3, hedef değerin başka bir işlem tarafından değiştirildiğini gösterir. Bu değeri ve işlem günlüğünü koruyarak hangi kaynağın değiştiğini inceleyin. Kaldırılan masaüstü programını kaydedilen kaynaktan, Store uygulamasını kendi Store sayfasından yeniden kurabilirsiniz. `restore-all` işleminin kapsamı servis günlüğündeki ayarlardır.

## AdaptiveOS'u kaldırma veya güncelleme

İhtiyaç duyacağınız uygulama adlarını ve yeniden kurulum kaynaklarını önce saklayın. Başarılı kaldırma, kurulum diziniyle birlikte buradaki işlem kayıtlarını da siler. Aynı hesaptan yükseltilmiş 64 bit Windows PowerShell'de depo kökünde çalıştırın.

```powershell
& .\tools\Uninstall-AdaptiveOS.ps1
Get-Service -Name AdaptiveOS -ErrorAction SilentlyContinue
Get-ScheduledTask -TaskName 'AdaptiveOS Agent' -ErrorAction SilentlyContinue
```

Normal sonuçta betik `AdaptiveOS journal restored and installation removed.` yazar. Son iki sorgu boş döner. Kaldırıcı görev ve servis kaydını denetler, servisi durdurur ve kurulu kodla çevrimdışı geri alma yapar. Geri alma başarısızsa veya kayıt izinleri beklenenden farklıysa hata mesajını saklayın. Dosyaları elle silmek kurtarma için gereken bilgiyi kaybettirebilir. [Kaldırıcı](../tools/Uninstall-AdaptiveOS.ps1)

Güncellemede önce eski kurulumu o sürümün kaldırma betiğiyle kaldırın. Ardından seçtiğiniz revizyonun kaynağından normal kurulumu yapın. Kurucu mevcut bir servis, görev veya kurulum klasörü bulduğunda durur.

## Sık karşılaşılan durumlar

| Belirti | Kontrol |
|---|---|
| Uyumlu SDK bulunamıyor | Depo kökünde `dotnet --list-sdks` ve `dotnet --version` çalıştırın. 10.0.400 veya uygun daha yeni kararlı 10.0 özellik bandını ve x64 kurulumu kontrol edin. |
| Kurucu Runtime ya da Desktop Runtime istiyor | `& "$env:ProgramFiles\dotnet\dotnet.exe" --list-runtimes` çıktısına bakın. Servisin kullandığı makine genelindeki host ile geliştirme SDK'sı farklı konumlarda olabilir. |
| PowerShell betiğinin çalışması engellendi | `Get-ExecutionPolicy -List` ile etkin politikayı kontrol edin. Kurum tarafından yönetilen cihazlarda yetkili yöneticinin onayladığı yordamı kullanın. |
| Servis beş saniyede yanıt vermedi | `Get-Service AdaptiveOS` ile durumu kontrol edin. Kaynaktan derlenen CLI ile kurulu servisin aynı revizyondan geldiğini doğrulayın. |
| `access-denied` veya boş geçmiş | Makine geneli geçmiş ve yazma işlemleri için aynı hesabın yükseltilmiş oturumunu kullanın. Yeni başlayan servise ilk ölçüm için yaklaşık 15 saniye verin. |
| `safe-mode` | Art arda üç beklenmeyen kesintiden sonra servis geri alma dener. Önce kapanma nedenini ve `service-status` çıktısını inceleyin. Sorun giderildikten sonra yönetici olarak `& $cli service-reset-safe-mode` çalıştırın. |
| Kaldırıcı açıldı, program hâlâ listede | Yayıncının sihirbazını tamamlayıp **Yüklü uygulamalar** penceresine dönün. Windows kaydı hâlâ varsa sonuç beklemede kalır. **Yenile** ile tekrar kontrol edebilirsiniz. |
| Windows geri yükleme noktası oluşturamadı | Ekran nedeni gösterir. İptal edebilir veya gösterilen uygulamalar için geri yükleme noktası olmadan devam etmeyi ayrıca onaylayabilirsiniz. |

Hata bildirirken komutu, revizyonu, yetki düzeyini ve kişisel bilgileri ayıklanmış hata satırını ekleyin. [Katkı rehberi](../CONTRIBUTING.md) · [Güvenlik bildirimi](../SECURITY.md)
