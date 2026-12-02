# Güvenlik ve geri alma

## Yetki modeli · 3 Aralık 2026

AdaptiveOS kişisel kullanım içindir. Yönetici yetkisi, LocalSystem servisi, zamanlanmış görevler ve imzalı çekirdek sürücüsü (PawnIO) kullanılabilir. Yetki tek başına engel değildir. Aşağıdaki kurallar donanımı ve Windows'un bütünlüğünü korur.

## Hiçbir profilde yapılmayanlar

- Fanı 0 RPM'e kilitlemek, fanı durdurmak veya donanımın termal korumalarını (Tctl, PROCHOT, ACPI trip point) kapatmak.
- Haritası çıkarılmamış EC adreslerine yazmak. EC okumak serbesttir.
- SMU'ya üreticinin varsayılanının üzerinde güç veya sıcaklık limiti yazmak. Limit yalnız varsayılan ile daha düşük değerler arasında oynatılır.
- WinRing0 ve Microsoft Vulnerable Driver Blocklist'teki sürücüler, test imzası, sürücü imza denetimini kapatmak.
- Defender, VBS/HVCI, Secure Boot ve Windows Update'i kapatmak veya bileşen deposundan geri getirilemez şekilde parça silmek.
- Oyun anti-cheat'lerinin koruduğu süreçlere tutamaç açmak veya enjeksiyon yapmak.

## Değişiklik sınıfları

| Sınıf | Tanım | Örnek | Uygulama koşulu |
|---|---|---|---|
| A | Anında ve tam geri alınır, yeniden başlatma gerekmez | Süreç önceliği, EcoQoS, CPU Sets, etkin güç şeması, SMU limiti (yeniden başlatmada sıfırlanır) | Karar motoru otomatik uygular |
| B | Geri alınır ama oturum kapatma, yeniden başlatma veya servis yeniden başlatması ister | Servis başlangıç türü, zamanlanmış görev, başlangıç girdisi, isteğe bağlı özellik, politika kaydı | Profil seçimiyle uygulanır, öğe listesi kullanıcıya gösterilir |
| C | Yerel kopyadan geri getirilemez, kaynak (Store, winget, ISO) gerekir | Provizyonlu AppX kaldırma | Öğe başına onay, geri getirme kaynağı journal'a yazılır |

Otomatik karar motoru yalnız A sınıfında çalışır. B ve C debloat profillerinde, kullanıcının gördüğü listeyle uygulanır.

## Journal protokolü

1. Değiştirilecek kaynağı tanımla: tür, kimlik, alt ayar ve AC/DC gibi tüm boyutlar. Süreç hedefinde PID ile oluşturulma zamanı birlikte kullanılır.
2. Özgün değeri oku ve kaydı diske boşalt. Kayıt başarısızsa yazım yapılmaz.
3. Yazmadan hemen önce beklenen güncel durumu yeniden doğrula. Aynı kaynağa eşzamanlı yazımlar hakem üzerinden sıralanır.
4. Yaz ve geri oku. İstenen değer görülürse `applied`, özgün değer görülürse `failed` kaydet. Tanınmayan bir değer görülürse `conflict` kaydet ve onu koru. Yazımın sonucu kesinti nedeniyle belirsizse, `pending` açılışta geri okunarak uzlaştırılır.
5. Geri alırken tam özgün değeri kullan ve geri oku. Kaynağı kullanıcı veya Windows başka bir değere çektiyse dokunma, kaydı `conflict` yap.

## Kurtarma yolları

- **Servis açılışı.** `pending` ve `applied` kayıtlar uzlaştırılır. A sınıfı süreç kayıtlarının hedefi kapanmışsa kayıt kapanır.
- **Panik geri alma.** Agent kısayolu ve `AdaptiveOS.Cli restore-all` yükseltilmiş istemci belirteciyle servise gider. Servis etkin kayıtları ters sırada geri alır, değerleri geri okur ve çakışmaları bildirir.
- **Güvenli mod:** Servis art arda üç kez çökerse otomatik geri alma çalışır ve karar motoru kullanıcı yeniden açana kadar devre dışı kalır.
- **Termal acil durum:** SMU sıcaklığı okunabiliyorsa ve üreticinin limitine yaklaşırsa bütün performans kararları geri çekilir, sessiz/düşük güç hedefi uygulanır. Fan ve PROCHOT davranışına dokunulmaz.
- **Debloat öncesi:** B ve C sınıfı bir profilden önce Sistem Geri Yükleme noktası oluşturulur. Oluşturulamazsa kullanıcıya bildirilir.

## Anti-cheat uyumu

AdaptiveOS açık kaynaktır ve farklı oyunlar oynayan kullanıcılarda çalışacaktır. Kurallar tek bir anti-cheat'e değil, çekirdek düzeyinde çalışan bütün anti-cheat'lere göre yazılır. Bu sistemler oyun sürecine açılan tutamaçları kısıtlar, tanımadıkları veya riskli buldukları sürücüleri engelleyebilir ve kendi servisleri kapalıysa oyunu açmaz. Hedef ban riski taşımamak ve oyunun açılmasını engellememektir.

| Anti-cheat | Örnek oyunlar | Servis / sürücü adı deseni |
|---|---|---|
| Riot Vanguard | Valorant, League of Legends | `vgc`, `vgk` |
| Easy Anti-Cheat | Fortnite, Apex Legends, Elden Ring | `EasyAntiCheat*` |
| BattlEye | PUBG, Rainbow Six Siege, DayZ | `BEService`, `BEDaisy` |
| EA Javelin AntiCheat | Battlefield, EA SPORTS FC | `EAAntiCheat*` |
| FACEIT / ESEA | CS2 üçüncü taraf ligleri | `FACEIT*`, `ESEADriver*` |
| Ricochet | Call of Duty | cihazda doğrulanacak |
| nProtect GameGuard, XIGNCODE3, mhyprot, Tencent ACE | Çeşitli çevrim içi oyunlar | `GameGuard`/`npggsvc`, `xhunter*`, `mhyprot*`, cihazda doğrulanacak |

Tablodaki ad desenleri kaynak dosyada (`anticheat.json`) veri olarak tutulur, kod değişmeden katkıyla genişletilir. "Doğrulanacak" satırlar gerçek bir kurulumda gözlenince kesinleşir.

1. **Algılama:** SENS modülü bu listedeki servis ve sürücüleri durumlarıyla raporlar. Herhangi biri çalışıyorsa veya ön plandaki süreç korunan bir oyunsa Game senaryosu anti-cheat kipine girer.
2. **Oyun sürecine dokunulmaz:** Anti-cheat'in koruduğu sürece tutamaç açılmaz, enjeksiyon yapılmaz, affinity/CPU Sets yazılmaz. Oyuna öncelik gerekiyorsa Windows'un kendi başlatma ayarı kullanılır: `Image File Execution Options\<exe>\PerfOptions` altındaki `CpuPriorityClass` ve `IoPriority` değerlerini çekirdek süreç oluşurken uygular, AdaptiveOS'un tutamaç açması gerekmez. Bu değer journal'a B sınıfı olarak yazılır.
3. **Oyunu değil çevresini yönet:** Game senaryosunda kazanç arka plan süreçlerinin kısılmasından, güç şemasından ve GPU tercihinden gelir.
4. **Sürücü:** Çekirdek anti-cheat'i çalışırken PawnIO tutamaçları kapatılır. SMU limitleri oyundan önce yazılır ve donanımda kalır (HW-02'de doğrulanacak). Bir anti-cheat PawnIO yüklüyken oyunu engellerse PawnIO servisi isteğe bağlı başlatmaya alınır ve o anti-cheat etkinken durdurulur.
5. **Debloat koruma listesi:** Anti-cheat servisleri ve sürücüleri, oyun başlatıcılarının servisleri, Gaming Services ve bunların zamanlanmış görevleri hiçbir profilde devre dışı bırakılmaz. Vanguard ve bazı diğerleri TPM 2.0 ve Secure Boot ister, ikisi zaten korunur.
6. **Doğrulama:** Süreç ve güç motoru her sürümde en az Vanguard ve bir başka çekirdek anti-cheat'li oyun (referans makinede bir EA oyunu) açıkken bir maç boyunca çalıştırılır. Diğer anti-cheat'ler için kullanıcı raporları sorun şablonuyla toplanır. Anti-cheat hata kodu, oyun içi uyarı veya oturum düşmesi görülürse ilgili eylem Game senaryosundan çıkarılır.

## Donanım erişimi

- OEM WMI metodu, girdi seçicisi, dönüş durumu ve birimi bu BIOS'ta (Insyde V1.11) doğrulanmadan çağrılmaz. Önce `Get` metodları bilinen bir referansla (ör. kulakla fan devri değişimi, PawnIO EC okuması) karşılaştırılır. `Set` metodları ancak geri dönüş yolu doğrulandıktan sonra denenir.
- PawnIO modülleri yalnız okumayla başlar. SMU yazımı önce okunan varsayılanın altına, kısa süreli ve geri okunarak denenir.
- GPU sorgusu ekleyen her değişiklik dGPU güç durumuna etkisiyle birlikte kabul edilir. Motor kullanımının sıfır olması D3cold kanıtı değildir.
- Sürücü imzası tek başına güvenlik veya model uyumluluğu kanıtı değildir. PawnIO ve modüllerinin sürümü, imzası ve lisansı [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) içine kaydedilir.
