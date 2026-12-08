<!-- SPDX-License-Identifier: GPL-3.0-or-later -->
# Güvenlik bildirimi ve yerel veriler

AdaptiveOS'un Windows servisi LocalSystem olarak çalışır. Yerel bir kullanıcının yetkisi dışında servis işlemi başlatabilmesi, kurulum dosyalarını değiştirebilmesi veya başka bir hesaba ait süreç geçmişini okuyabilmesi güvenlik bildirimi konusudur. Yanlış ölçüm, eksik uygulama adı veya arayüz hatası için normal hata kaydını kullanabilirsiniz. [Hata bildirimleri](https://github.com/slymanmrcansanan/AdaptiveOS/issues)

## Bir güvenlik sorununu bildirme

1. Deponun **Security** sayfasını açın. **Report a vulnerability** düğmesi görünüyorsa özel rapor oluşturun. Düğmenin görünmesi depo sahibinin GitHub ayarına bağlıdır. [AdaptiveOS Security](https://github.com/slymanmrcansanan/AdaptiveOS/security) · [GitHub'ın özel bildirim açıklaması](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/report-privately)
2. Özel form görünmüyorsa Issues üzerinden yalnızca **“Özel güvenlik bildirimi için iletişim kanalı rica ediyorum”** şeklinde iletişim isteyin. Teknik ayrıntıları, kayıtları ve örnek dosyaları bakım sorumlusunun bildirdiği özel kanala saklayın.
3. Özel rapora etkilenen commit'i, Windows sürümünü, işlemi yapan hesabın yetkisini, etkilenen bileşeni ve gözlenen etkiyi yazın. Küçük, kişisel veriden arındırılmış bir örnek varsa ekleyin. Bakım sorumlusu bu bilgilerle sürümü ve düzeltmeyi doğrulayabilir.

Proje kaynak kodundan geliştirilir. Bildirimde tam revizyon kullanmak, aynı dalın farklı tarihlerdeki davranışlarını ayırmayı sağlar.

## Yetki ve veri sınırları

| Bileşen | Ne görür ve nerede tutar? |
|---|---|
| CLI | CPU, bellek, güç kaynağı ve istenen envanteri yerelde okur. JSON/JSONL standart çıktıya gider. Dosyaya yönlendirilen çıktı, snapshot ve PowerShell transcript'i kaydettiğiniz yerde kalır. |
| Agent | Ön plandaki süreç kimliğini, boşta kalma süresini, tam ekran ve oturum durumunu yerel named pipe üzerinden servise iletir. Kurulum hesabına ait tepsi görevi en yüksek yetkiyle çalışır. |
| Servis | Süreç yükü geçmişinin son 60 penceresini bellekte tutar. Servis yeniden başlayınca geçmiş yeniden oluşur. Geçerli oturumun durumuna yerel etkileşimli kullanıcı, makine genelindeki süreç geçmişine yükseltilmiş istemci erişebilir. |
| Ayar değişiklikleri | `%ProgramFiles%\AdaptiveOS\data\journal.json` özgün ve uygulanan değerler ile hedef kimliğini saklar. `run-state` kesintilerden sonra güvenli moda geçmek için kullanılır. Kurulum ve veri dizini SYSTEM ve yerel yönetici izinleriyle korunur. |
| Uygulama kaldırma | `data\appx-<SID>\` altında hesap bazında işlem kayıtları tutulur. Kayda göre paket kimliği, sürüm, program adı/yayıncısı, yeniden kurulum kaynağı, geri yükleme noktası ve zaman bilgisi bulunabilir. Store bağlantısını açmak veya yayıncı kaldırıcısını başlatmak ilgili dış uygulamaya geçer. |

Servis ve Agent, ölçümleri bu bilgisayarda işler. Kaynak derlemesinin araç indirmeleri, Microsoft Store ve yayıncıların kendi kurulum/kaldırma araçları kendi bağlantılarını kullanabilir. [Veri akışı ve IPC sınırları](ARCHITECTURE.md) · [Kaldırma betiği](tools/Uninstall-AdaptiveOS.ps1)

## Günlük paylaşmadan önce

Bir hata satırındaki komut adı, hata kodu, Windows build'i ve yetki düzeyi genellikle ilk incelemeye yeter. Süreç adları ve zaman çizelgesi kullanım alışkanlıklarını gösterebilir. Hesap adı/SID, kullanıcı dizini, özel proje yolu, cihaz adı, erişim belirteci ve kişisel URL'leri çıkarın. Aynı hedefi birden çok satırda göstermek gerekiyorsa tutarlı bir örnek ad kullanın. `artifacts/` ve kurulumun `data/` klasörünü topluca issue veya PR'a eklemek yerine ilgili satırları seçin.

Servis değişikliğini durdurmak için panik kısayolu `Ctrl+Alt+Shift+R` veya yönetici CLI'sındaki `restore-all` kullanılabilir. Geri alma çakışması ve çevrimdışı kurtarma adımları kullanım rehberindedir. [Kurtarma](docs/KULLANIM.md) · [Donanım ve anti-cheat sınırları](SAFETY.md)
