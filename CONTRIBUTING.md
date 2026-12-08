<!-- SPDX-License-Identifier: GPL-3.0-or-later -->
# AdaptiveOS'a katkı

Hata raporu, başka bir cihazda ölçüm, belge düzeltmesi ve kod değişikliği kabul edilen katkı türleridir. Mevcut işleri Kanban'da, bir özelliğin tamamlanması için gereken kanıtı yol haritasında görebilirsiniz. Bir kart üzerinde çalışıyorsanız kimliğini PR açıklamasında kullanın. [Kanban](KANBAN.html) · [Yol haritası](ROADMAP.md)

## Kaynaktan geliştirme

1. Depoyu GitHub'da kendi hesabınıza fork edin ve fork'unuzu klonlayın. Ana depoda yazma yetkiniz varsa kendi dalınızı orada açabilirsiniz.
2. Depo kökünde `git switch -c duzeltme/kisa-aciklama` ile bir dal açın. `git rev-parse --short HEAD` başlangıç revizyonunu verir.
3. `dotnet --version` ile seçilen SDK'yı kontrol edin. `global.json` kararlı .NET 10 SDK, 10.0.400 özellik bandı veya daha yenisini ister. Kaynak kopyasına SDK eklemeniz gerekmez. [SDK ayarları](global.json) · [Derleme ve ilk çalıştırma](README.md)

| Alan | Kodun yeri ve sınırı |
|---|---|
| Platformdan bağımsız kararlar | `src/AdaptiveOS.Core`. Modeller, karar kuralları ve journal. Testler Core'un işletim sistemine özel bir hedef tanımlamadığını ve P/Invoke içermediğini kontrol eder. |
| Windows erişimi | `src/AdaptiveOS.Platform`. Sayaçlar, süreç kimliği, güç bildirimleri ve Windows eyleyicileri. |
| Servis ve IPC | `src/AdaptiveOS.Service`. Makine genelindeki işlemler, yetki kontrolü, başlangıçta kurtarma. |
| Kullanıcı oturumu | `src/AdaptiveOS.Agent`. Tepsi, masaüstü olayları ve uygulama kaldırma onayı. |
| Tanı ve cihaz deneyleri | `src/AdaptiveOS.Cli` ve `tools/`. CLI'nin JSON alanlarını kullanan betikleri sözleşme değişikliklerinde birlikte kontrol edin. |

## Hangi testi çalıştırmalıyım?

**Windows x64, normal kullanıcı.** Depo kökünde aşağıdaki komut Release derlemesini yapar, iki test programını, bellek içi uygulama kaldırma denemelerini ve canlı bir CLI ölçümünü çalıştırır. Windows testleri kendilerine ait test süreçlerinin ayarlarını değiştirip geri okur. Başarı ve hata sayıları konsolda görünür.

```powershell
.\tools\Test-Project.ps1
```

**macOS.** Uyumlu SDK ile çözümü derleyip Core testlerini çalıştırın. Windows hedefleme paketleri ilk derlemede indirilebilir. Windows API davranışı için Windows üzerinde alınmış bir sonuç gerekir.

```bash
dotnet build AdaptiveOS.sln -c Release -m:1
dotnet run --project tests/AdaptiveOS.Core.Tests -c Release --no-build
```

**Donanıma veya yetkiye bağlı değişiklikler.** Servis kurma/kaldırma, oturum açılışı görevi ve çökme sonrası kurtarma için temiz bir Windows test kurulumundaki `just test-acer` akışını kullanın. Yeni bir eyleyiciyi **uygula → geri oku → geri al → geri oku** sırasıyla sınayın. Kullanıcının uygulamalarını kaldırmadan Shell yolunu sınamak için standart oturumda `powershell.exe -NoProfile -File .\tests\Test-DesktopRemoval.ps1` çalıştırılabilir. [Cihaz deneyleri](docs/ACER-DOGRULAMA.md) · [Güvenlik sınırları](SAFETY.md)

## Hata veya cihaz sonucu bildirme

Önce benzer açık kaydı arayın. Sonra ilgili komutu veya tepsi eylemini, beklediğiniz sonucu ve gerçekte gördüğünüz sonucu yazın. `git rev-parse --short HEAD`, `dotnet --version`, Windows build'i ve oturumun standart/yönetici oluşu çoğu raporu yeniden sınamak için yeterlidir. Bir güç veya performans sorununda cihaz modeli, priz/pil durumu, ölçüm süresi ve karşılaştırma koşulunu da ekleyin. Ham makine geçmişi yerine kişisel bilgileri çıkarılmış birkaç ilgili satır paylaşın. [GitHub Issues](https://github.com/slymanmrcansanan/AdaptiveOS/issues) · [Hassas bulgular için bildirim yolu](SECURITY.md)

## Pull request hazırlama

- Bir PR'da aynı kullanıcı davranışını değiştiren kodu, bunun testini ve kullanım belgesini birlikte tutun. Başlıkta kullanıcı açısından değişen işi belirtin.
- Açıklamaya başlangıç durumunu, değişikliğin gerekçesini ve çalıştırdığınız **gerçek komutu ve sonucunu** yazın. Yalnız macOS'ta sınanan bir değişikliğin Windows cihaz testi beklediğini belirtin.
- Öncelik, güç veya donanım davranışındaki değişikliklerde hedefin nasıl doğrulandığını ve önceki değerin nasıl geri yüklendiğini gösterin. Grafik işlemci sorgularında uyuyan dGPU üzerindeki etkiyi cihazda ölçün.
- Yeni kaynak dosyasına diline uygun yorumla `SPDX-License-Identifier: GPL-3.0-or-later` ekleyin. Üçüncü taraftan alınan içerikte özgün lisans/telif bildirimini koruyun, dosyayı ve tam kaynak revizyonunu kaydedin. [Lisans ve kaynak kayıtları](THIRD_PARTY_LICENSES.md)
- Mimari kararlar `ARCHITECTURE.md`, cihaz gözlemleri `HARDWARE.md`, kullanıcıya ulaşan değişiklikler `CHANGELOG.md` içinde tutulur. Kapsamlı çalışma kuralları [AGENTS.md](AGENTS.md) içindedir.

## Kaynak veya ikili sürüm dağıtırken

Yayımlanacak revizyonu temiz bir kopyadan derleyin ve test çıktısını o commit kimliğiyle eşleştirin. Paket içeriğini gözden geçirin. Kaynak dağıtımında `LICENSE` ve varsa özgün üçüncü taraf bildirimleri korunur. İkili dağıtımda ilgili sürümün karşılık gelen kaynak kodu, derleme/kurulum betikleri ve dağıtılan bileşenlerin lisansları için GPL'nin dağıtım koşullarını kontrol edin. Yerel SDK, kişisel ölçüm dosyaları ve makineye ait journal kayıtları yayın paketinin parçası değildir. [GPLv3, özellikle bölümler 4–6](LICENSE) · [Bağımlılık kaydı](THIRD_PARTY_LICENSES.md)
