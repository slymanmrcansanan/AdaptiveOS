# AdaptiveOS yol haritası

Fazların çıktıları ve geçiş koşulları aşağıdadır. Güncel iş durumu ve sıradaki kart için [Kanban panosunu aç](KANBAN.html).

## Aşama 1 · çalışan ilk prototip

| Teslim | Durum ve kabul kanıtı |
|---|---|
| Ortam ve kaynak incelemesi | Tamamlandı. Dokuz başlangıç belgesi incelendi. Proje yerel .NET 10 SDK ile derleniyor. Upstream kaynak ve lisans bağlantıları araştırma belgelerinde. |
| Standart kullanıcı ölçümü | Tamamlandı. Referans makinede CPU, bellek, pil/AC ve etkin plan okundu. CPU bağımsız Windows PerfOS sayacıyla, bellek işletim sistemi envanteriyle, plan powercfg ile karşılaştırıldı. |
| Güç olayları ve adaptif aralık | Bildirim kaydı, Windows'un ilk bildirimi, zamanlayıcı ve histerezis çalıştı. Fiziksel fiş geçişi ve askıdan dönüş ayrı deneylerdir. |
| Donanım keşfi | BIOS/CPU ve kayıtlı ekran sürücüsü envanteri çalışıyor. Acer şeması ve örnek erişimi iki yetki düzeyinde sınandı. Fan RPM, CPU paket sıcaklığı ve D3cold açık. |
| Geri alma temeli | Gerçek etkin plan GUID'sinin kalıcı snapshot'ı ve çakışma önizlemesi çalışıyor. Gerçek müdahale ve kurtarma sonraki aşamada. |
| Tekrar üretilebilir doğrulama | Release derlemesi, paketsiz test programı ve süreç ölçüm betiği hazır. Komutlar [README.md](README.md), cihaz sonuçları [HARDWARE.md](HARDWARE.md) içinde. |

## Çalışma sırası ve geçiş koşulları

| Faz | Kullanıcıya ulaşacak sonuç | Sonraki kararı belirleyen kanıt |
|---|---|---|
| 2 · Günlük kullanımda ölçüm | Fiş geçişini ve uykudan dönüşü doğru gösteren temel ölçüm | Gerçek pil/priz geçişi, zaman damgaları ve uzun koşular doğrulanır. Uygulama kapalıyken aynı iş yükünde temel ölçüm alınır. |
| 3 · Salt okunur WPF tepsisi | Tek tıkla mevcut plan, güç kaynağı, CPU ve bellek görünür. Pencere kapalıyken uygulama olay bekler. | CLI ile aynı veri sözleşmesi, tepside sıfır periyodik örnek, tam çıkış ve aç/kapa sonrasında kararlı bellek. Kaynak maliyeti [mimari belgedeki deneyle](ARCHITECTURE.md) ölçülür. İlk kullanılabilir masaüstü sürümü burada biter. |
| 4 · Tek geri alınabilir işlem | Kullanıcı onayıyla mevcut planlar arasında geçiş ve tam özgün plana dönüş | Önce sahte sağlayıcıyla, sonra onaylı gerçek cihaz deneyiyle kesinti, tekrar ve eşzamanlı istekler sınanır. Kullanıcı başka plan seçtiyse geri alma durur. [Güvenlik koşulları](SAFETY.md) |
| 5 · Bir adaptif kural | Örneğin pil/priz durumuna göre kullanıcının seçtiği planı uygulama | Windows'un mevcut otomatik davranışıyla aynı iş yükünde tekrarlı karşılaştırma yapılır. Enerji veya tepki süresinde ölçüm değişkenliğini aşan fayda görülür ve diğer ölçüt bozulmazsa kural ürünleşir. Aksi halde elle seçim ve izleme korunur. |

## Koşullu araştırmalar

- **Acer sensörleri ve termal yönetim.** A715-42G / BIOS V1.11 için belgelenmiş girdi, dönüş durumu, birim ve bağımsız karşılaştırma kaynağı gerekir. Fan desteği doğrulanamasa da tepsi ve güç planı fazları tamamlanabilir.
- **dGPU.** İz sağlayıcısının ne gözlediği ve gözlemin GPU'yu uyandırıp uyandırmadığı ayrıca sınanır. Motor kullanımından D3cold veya sorumlu süreç çıkarılmaz.
- **Süreç önceliği, EPP/boost ve debloat.** Her öneri için somut kullanıcı sorunu, ölçülebilir kazanım ve geri alma kapsamı belirlenirse ayrı değerlendirme yapılır.

Ses, enerji ve masaüstü gecikmesi için kazanım ölçülmedi. Önceki “%100 garantili” sınıflandırması kaldırıldı.
