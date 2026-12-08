# Bağımlılıklar ve lisans kanıtları

## Proje lisansı · 2026-12-03

AdaptiveOS'un özgün kodunun lisans seçimi **GPL-3.0-or-later**'dır. Depodaki GPLv3 metninin SHA-256 değeri `3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986`. Yeni özgün kaynaklarda dosya biçimine uygun SPDX bildirimi kullanılır. [Lisans metni](LICENSE) · [SPDX tanımı](https://spdx.org/licenses/GPL-3.0-or-later.html)

Referans incelemesiyle kod aktarımı ayrı kaydedilir. Bir dosya, varlık veya ikili bileşen dağıtıma girecekse kullanılan revizyondaki dosya başlığı, istisnalar, alt bileşenler ve dağıtım biçimi birlikte incelenir. İlgili telif ve lisans metni bileşenle birlikte korunur.

### Kod alırken

| Kaynağın lisansı | Yapılacak |
|---|---|
| MIT | Telif satırını ve lisans metnini dosya başında veya `third_party/` altında koru. |
| MPL-2.0 | Dosyanın özgün bildirimlerini, dosya düzeyindeki kaynak sunma koşullarını ve ikincil lisansla ilgili işaretleri incele. [Mozilla MPL SSS](https://www.mozilla.org/en-US/MPL/2.0/FAQ/) |
| LGPL / GPL | Tam sürümü, `-only` veya `-or-later` seçimini, istisnaları ve birleştirme biçimini kaydet. Değişiklik bildirimlerini, kaynak sağlama ve varsa yeniden bağlama koşullarını ilgili lisans metninden kontrol et. |
| Tescilli (Process Lasso, Fan Control, Autoruns) | Kod, ikili veya kaynak dışı varlık alınmaz. Yalnız davranış referansı. |

Aktarım yapıldığında ayrı bir **dağıtılan bileşenler** kaydına bileşen adını, kaynak URL'sini ve tam commit'i, özgün dosya yolunu, depodaki hedef yolu, telif sahibini, lisansı, yerel değişiklikleri ve bildirim metninin konumunu ekleyin. Aşağıdaki tarihli tablo araştırma geçmişidir. PawnIO donanım yol haritasındadır.

## Bağımlılıklar

Çözümde beş ürün projesi ve iki test programı vardır. Proje dosyalarında harici NuGet `PackageReference` bildirimi bulunmaz. Windows API'leri, Windows PowerShell 5.1 AppX modülü ve .NET 10 çalışma zamanı makineden sağlanır. SDK derleme aracıdır. Kurucu `--self-contained false` ile yayımlar. Mevcut kaynak ağacında dağıtılan bir üçüncü taraf çekirdek sürücüsü yoktur. [Çözüm](AdaptiveOS.sln) · [Kurucu](tools/Install-AdaptiveOS.ps1)

## İncelenen depolar · 2026-12-02

Her bağlantı incelenen revizyondaki kök lisans dosyasına gider. Tablo yalnız metnin kimliğini kaydeder. Bir bileşeni dağıtma kararı için kullanılacak dosya, sürüm, alt bileşenler, bildirimler ve yükümlülükler ayrıca incelenir.

| Depo | Kök lisans | İncelenen dosya |
|---|---|---|
| Raphire/Win11Debloat | MIT | [38a950ba1](https://github.com/Raphire/Win11Debloat/blob/38a950ba112cde9c837e7d54382ed506f7996472/LICENSE) |
| ChrisTitusTech/winutil | MIT | [b1b01a53c](https://github.com/ChrisTitusTech/winutil/blob/b1b01a53c6251930d719935ecd84e0eaf318669e/LICENSE) |
| farag2/Sophia-Script-for-Windows | MIT | [196ac8e52](https://github.com/farag2/Sophia-Script-for-Windows/blob/196ac8e5241b27c748ea1bf0c2bce88cf207d0f0/LICENSE) |
| LibreHardwareMonitor/LibreHardwareMonitor | MPL 2.0 | [9e2d677ce](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/9e2d677cefff5c614ecc38da88fbc447eb478e2a/LICENSE) |
| FlyGoat/RyzenAdj | LGPL v3 | [44438e1ba](https://github.com/FlyGoat/RyzenAdj/blob/44438e1ba2bd5882b7ce68b6d2cfae9599fcf2b8/LICENSE) |
| JamesCJ60/Universal-x86-Tuning-Utility | GPL v3 | [c6fa1825d](https://github.com/JamesCJ60/Universal-x86-Tuning-Utility/blob/c6fa1825d0c621099f94be1ae04ce65c3fa4cc86/LICENSE) |
| hirschmann/nbfc | GPL v3 ana metni | [fc9fb9701](https://github.com/hirschmann/nbfc/blob/fc9fb970155607d9ebc994f9e99c8ee09121e628/LICENSE.md) |
| UraniumDonut/nbfc-revive | GPL v3 ana metni | [20510f065](https://github.com/UraniumDonut/nbfc-revive/blob/20510f065c1679f418a6e1a8aaef769a9ae2e101/LICENSE.md) |
| nbfc-linux/nbfc-linux | GPL v3 | [a110c148a](https://github.com/nbfc-linux/nbfc-linux/blob/a110c148ad8ef6204429f2199fda92b795343e4e/LICENSE) |
| TatshSiow/Winderust | GPL v3 | [5d627fe2b](https://github.com/TatshSiow/Winderust/blob/5d627fe2bf1b760ce4e67d786f37f91f26693100/LICENSE) |
| seerge/g-helper | GPL v3 | [f4b1435fe](https://github.com/seerge/g-helper/blob/f4b1435fecdee4b6bf4e9c0efa1d25944a8237b6/LICENSE) |
| Rem0o/FanControl.Releases | Fan Control License Agreement | [4b4884e8a](https://github.com/Rem0o/FanControl.Releases/blob/4b4884e8a40581b5adb48b2f621750d917ae1398/LICENSE) |

Bitsum Process Lasso ürün açıklaması mimari referanstır. Üretici kaynak kodu veya ikili bileşeni kullanılmadı. Linux acer-wmi yalnız model eşlemesinin incelenmesinde kullanıldı. [Bitsum](https://bitsum.com/how-probalance-works/) · [Linux sürücü kaynağı ve SPDX bildirimi](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c)

NBFC çatallarının alt bileşen lisansları kod alınmadan önce dosya düzeyinde kontrol edilir. AtlasOS kök lisansı revizyonuyla bu tabloya eklenecek. PawnIO sürücüsü ve modüllerinin lisansı HW-01 kartında kaydedilecek.
