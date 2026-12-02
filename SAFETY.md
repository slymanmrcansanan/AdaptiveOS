# Güvenlik ve geri alma

## Prototipin erişimi

CLI Windows ölçüm API'lerini, envanter için kayıt defterini ve güç kaynağı bildirimini kullanır. Yazdığı tek kalıcı uygulama verisi, kullanıcının açıkça istediği snapshot dosyasıdır. Geliştirme araçlarının kurulumu ve isteğe bağlı WMI keşfi telemetri döngüsünün dışındadır.

Belgelenmemiş BIOS/EC/SMU yazımları, fanı zorla 0 RPM yapma, termal korumaları kaldırma, Defender/VBS/HVCI/Secure Boot ve sürücü imza denetimini zayıflatma yasaktır. Windows Update ve anti-cheat uyumluluğu korunur. WinRing0 ve incelenmemiş üçüncü taraf sürücüleri projeye alınmaz. Sürücü imzası tek başına güvenlik ya da model uyumluluğu kanıtı değildir.

OEM keşfi sınıf ve örnek sorgularıyla sınırlıdır. Bir metodun `Get` öneki, girdi seçicilerinin, dönüş durumunun, birimin veya cihazdaki etkisinin kanıtı değildir. Acer için model ve BIOS'a uygun çağrı sözleşmesi doğrulanmadan metod çalıştırılmaz. ACPI termal bölge verisi elde edilse bile bölgenin eşlemesi olmadan CPU paket sıcaklığı olarak yayımlanmaz.

GPU envanteri kayıtlı sürücü bilgisinden gelir. NVIDIA araçları, DXGI ve GPU motor sayaçları sürekli örneklenmez. Sıfır motor yükü, PCI kimliği veya D3 değeri güç rayının kesildiğini kanıtlamaz. [Microsoft cihaz güç durumları](https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/device-sleeping-states)

## Etkin müdahaleden önce

1. Değiştirilecek alanı tanımla. Yalnız plan seçimi değişecekse özgün ve beklenen yeni GUID gerekir. Planın ayarları değişecekse alt grup, ayar ve özgün AC/DC değerleri de gerekir.
2. Kalıcı işlem kaydını müdahaleden önce yayımla. Kayıt başarısızsa dur. Gerçek yazıcı, aynı kaynaktaki eşzamanlı işlemleri sıralamalı ve beklenen güncel durumu yazımdan hemen önce yeniden doğrulamalıdır.
3. Yazımı geri okuyarak doğrula. Kesintiden sonra kaydı özgün, uygulanmış veya çakışan durum olarak uzlaştır. Kullanıcı veya OEM başka bir değer seçmişse müdahaleyi durdur.
4. Geri alırken tam özgün değeri kullan ve sonucu geri oku. Süreç müdahalesi eklenirse PID yeniden kullanımını da doğrula. OEM müdahalesi bağımsız güvenli dönüş yolu ve gerçek cihaz testi gerektirir.

Bugünkü CLI snapshot ve karşılaştırma önizlemesi sunar. Gerçek sistem yazımı, kesinti sırasında kurtarma ve fan kontrolü ayrı kabul testleri gerektirir.
