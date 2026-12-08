<!-- SPDX-License-Identifier: GPL-3.0-or-later -->
# Acer cihaz doğrulaması

Bu deneyler Acer Aspire A715-42G üzerinde telemetri, Windows servisi ve masaüstü davranışını ölçer. İlk katkınız için [standart test akışı](../CONTRIBUTING.md) yeterli bir başlangıçtır. Buradaki komutları depo kökünde çalıştırın. `just` komutları için proje rehberinde kullanılan sürüm 1.56 veya üstüdür.

| Koşu | Oturum ve etkiler |
|---|---|
| `just test` | Windows'ta Türkçe menü açar. Enter, fiziksel priz/pil ve uyku adımlarını içerir. Seçenek 1, kaynak maliyeti ile Windows sayaç karşılaştırmasını çalıştırır. |
| `just test-acer` | Yükseltilmiş PowerShell gerektirir. Temiz bir test kurulumunda servis ve görev oluşturur, servisi bilerek keser, kurtarmayı dener ve bu kurulumu kaldırır. |
| `powershell.exe -NoProfile -File .\tests\Test-DesktopRemoval.ps1` | Standart kullanıcı ve Explorer oturumu gerekir. Kendisine ait benzersiz geçici bir program kaydı oluşturup gerçek Shell kaldırma yoluyla siler, yeniden kaydeder ve temizler. |

Günlükler `artifacts/` altındadır. `just test` ve `just test-acer` aynı `artifacts/acer-test.txt` adını kullanır. Karşılaştıracağınız koşunun çıktısını bir sonraki deneyden önce ayrı adla saklayın. Referans sonuçlarını cihaz modeli, revizyon, Windows build'i ve priz/pil durumuyla birlikte okuyun. [Ölçüm kayıtları](../HARDWARE.md) · [Günlük paylaşımı](../SECURITY.md)

## F2 · Acer telemetri oturumu

Adaptör takılıyken Acer’da proje kökünden `just test` çalıştırın ve menüde **Enter** tuşuna basın. Otomatik kontrollerden sonra sarı istemler adaptörü ne zaman çıkarıp takacağınızı ve bilgisayarı ne zaman uyutacağınızı söyler. Boşta ölçüm sırasında bir sonraki istemi bekleyin.

Yalnız priz geçişini ve pilde boşta koşuyu ölçmek için adaptör takılı başlatıp menüde **2 + Enter** seçin. Boşta ölçüm yaklaşık altı dakika sürer.

Sonuç özetinde F2-01 için **Geçti**, F2-02 için **Kayıt alındı, incelenecek** ve her iki F2-03 koşulu için **Ölçüm alındı** beklenir. Bir adım ölçülemezse **Tekrar gerekli** olarak görünür ve diğer adımlar devam eder. Uyku kaydında ilk uyanış örneği ve izleme aralığı günlükten kontrol edilir.

Rapor için `artifacts/acer-test.txt` içinden ilgili ölçümleri ve hata satırlarını ayıklayın. Windows pil simgesi değiştiği halde F2-01 süreyi doldurursa bunu da belirtin. Yalnız priz geçişini yeniden ölçmek için mevcut Release çıktısıyla `& .\tools\Test-PowerTransitions.ps1` çalıştırabilirsiniz.

## CORE-03 ve CORE-04 · Toplu Acer doğrulaması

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

### CORE-04 · Masaüstü gözlemi

Aynı Acer oturumunda aşağıdaki koşuyu başlatın. İş yürürken iki uygulama arasında geçiş yapın. Tarayıcıda F11 ile tam ekrana girip çıkın. Ekran kilidini ayrıca gözlemlemek isterseniz kayıt sırasında kilitleyin, birkaç saniye sonra kilidi açın.

```powershell
New-Item -ItemType Directory -Path '.\artifacts' -Force | Out-Null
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

Geçişlerde `foregroundProcessId` ve `observedUtc` değişir. F11 sırasında `fullScreen` açılır ve kapanır. Kilit gözleminde PID 0 ve `presence` 1 beklenir. Panik kısayolundan sonra `activeEntries` 0 ve `validationApplied` false olmalıdır. Revizyonu ve ilgili durum geçişlerini bildirin. `artifacts/acer-agent-desktop.txt` ve otomatik koşu günlüklerinden gereken satırları paylaşmadan önce kişisel değerleri ayıklayın.
