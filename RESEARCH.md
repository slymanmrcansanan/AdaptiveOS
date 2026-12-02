# Teknik referanslar ve kaynak kodu incelemesi

## Başlangıç iddialarının denetimi · 2026-12-02

İlk envanter dokuz Markdown belgesinden oluşuyordu. Önceden hazırlanmış AdaptiveOS uygulaması veya test takımı bulunmuyordu.

| İncelenen iddia | Kaynaktan çıkarılabilen sonuç ve proje kararı |
|---|---|
| Acer WMI şeması fan profili veya RPM desteği gösterir | Linux acer-wmi kaynağı model eşlemesi ve aileye özgü sensör çözümlemesi içeriyor. Bir Windows MOF tanımı Aspire BIOS'unda aynı semantiği kanıtlamaz. Bu cihazda yalnız örnek erişimi sınandı. [acer-wmi kaynağı](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c) |
| G-Helper erişimi Acer'a taşınabilir | Kaynak ASUS ATKACPI aygıtını açıyor ve aygıta özel IOCTL gönderiyor. Model bilgisini uygulamanın geri kalanından ayırma fikri kullanılabilir. [AsusACPI.cs](https://github.com/seerge/g-helper/blob/f4b1435fecdee4b6bf4e9c0efa1d25944a8237b6/app/AsusACPI.cs) |
| RyzenAdj ve LibreHardwareMonitor doğrudan güvenli sensör sağlar | İncelenen RyzenAdj ağacı Windows için WinRing0 DLL/SYS dosyaları içeriyor. LibreHardwareMonitor'da PawnIO erişim kodu var. Bu bulgular hedef makinede güvenlik, HVCI, sensör birimleri veya model desteği sağlamaz. İki proje de prototipe alınmadı. [RyzenAdj Windows dosyaları](https://github.com/FlyGoat/RyzenAdj/tree/44438e1ba2bd5882b7ce68b6d2cfae9599fcf2b8/win32) · [PawnIo.cs](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/9e2d677cefff5c614ecc38da88fbc447eb478e2a/LibreHardwareMonitorLib/PawnIo/PawnIo.cs) |
| ProBalance yaklaşımı akıcılığı veya sessizliği garanti eder | Bitsum belirli arka plan süreçlerinin önceliğini geçici azaltmayı açıklıyor. Burada akıcılık, watt veya ses kazanımı için kontrollü karşılaştırma gerekir. [Bitsum ürün açıklaması](https://bitsum.com/how-probalance-works/) |
| PDH veya DXGI ile D3cold kesin belirlenebilir | Windows D3hot ve D3cold'u ayrı tanımlar. Motor kullanım sayacı ve kayıtlı aygıt kimliği fiziksel beslemeyi ölçmez. CLI bu alanı ölçülmemiş olarak bildirir. [Windows güç durumları](https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/device-sleeping-states) |
| Sistem çapında Git ve birden fazla native araç zinciri gerekir | Oturumun PATH'inde Git çalıştı. Resmi SDK arşivi ve yayın SHA-512 değeri doğrulanarak proje içine .NET kuruldu. Harici paket ve sürücü gerekmedi. [Microsoft 10.0 yayın verisi](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json) |

Mevcut servis durumu veya bir kayıt değeri, o değeri Win11Debloat'un yazdığını ispatlamaz. Geçmiş kullanım kullanıcı beyanıdır. Fanın boşta neden açıldığı, gerçek AC/DC geçiş gecikmesi ve GPU uyanmasının kaynağını belirleme açık deneylerdir. Lisans kanıtları [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) ve kullanılan Win32 işlevleri [ARCHITECTURE.md](ARCHITECTURE.md) içinde kayıtlıdır.
