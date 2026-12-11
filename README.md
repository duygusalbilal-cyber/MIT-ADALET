# UNREAL GAME FORGE — MİT EDITION

**MİT — GÖLGE HATTI** · Bölüm: **İstanbul — İlk İz** · Unreal Engine 5.9.0 · Win64

> Bu dal (`codex/unreal-game-forge-mit`) MIT-ADALET deposunun mevcut geçmişinin üzerine eklendi. Eski İlk İz prototipi `fa53dc2` commit'inde duruyor ve kendiliğinden geri yüklenmez. Uygulamadaki **MİT Projesi → Eski prototipi geri yükle (onaylı)** düğmesi, onayınızla bu dosyaları yalnızca boş bir yerel klasöre çıkarır.

Teslimat durumu: [docs/TESLIMAT-RAPORU.md](docs/TESLIMAT-RAPORU.md)

Unreal Engine 5 için Windows masaüstü proje yönetim aracı. Yeni bir oyunu tanımlarsınız; Forge gerçek bir Unreal C++ projesi üretir, seçtiğiniz oyun sistemlerinin kaynak kodunu ekler, dosyalarınızı geri alınabilir biçimde içe aktarır, Unreal Editor otomasyonuyla harita oluşturup doğrular ve oyunu Win64 olarak paketler.

> **Bu bir yapay zekâ uygulaması değildir.** Hiçbir ücretli API'ye bağlı değildir. Oyun tanımları kurallı bir sihirbaz ve JSON manifest üzerinden işlenir. Forge, gerçekten üretmediği harita, karakter veya sistemi üretilmiş gibi göstermez.

- Platform: Windows 10/11 x64
- Teknoloji: .NET 8 LTS + WPF (Türkçe ve İngilizce arayüz)
- Hedef motor: Unreal Engine 5.1 ve üzeri (otomatik algılanır). İlk hedef UE 5.9. **Gerçek motorla doğrulama durumu için [Uyumluluk](docs/UYUMLULUK.md) belgesine bakın.**

## Durum: ne çalışıyor, ne doğrulandı?

| Alan | Durum |
|---|---|
| Çekirdek kütüphane (proje üretimi, MİT profili ve tarayıcı, aktarım, ZIP güvenliği, yedek, sağlık + otomatik düzeltme, BuildCookRun, Git, rapor) | ✅ 49 otomatik test geçiyor (Linux; CI'da Windows) |
| Üretilen Unreal C++ kaynakları | ⚠️ Tutarlılık testleri geçiyor (tüm şablon × modül kombinasyonları). **Gerçek UE 5.x derlemesi henüz yapılmadı.** |
| Unreal Editor Python betikleri (içe aktarma, harita, doğrulama) | ⚠️ Sözdizimi denetlendi. **Gerçek Editor'da çalıştırılmadı.** |
| WPF arayüzü | ⚠️ Görünüm modelleri tip denetiminden geçti. Derleme ve pencere/sayfa duman testi GitHub Actions'ta (Windows) çalışır. |
| Setup EXE, taşınabilir ZIP | GitHub Actions'ta Inno Setup ile üretilir, sessiz kurulum/kaldırma testinden geçirilir. |
| Gerçek Unreal uçtan uca test | `tests/UnrealAutomation/run-e2e.ps1`: Unreal ve Visual Studio kurulu bir makinede çalıştırılmalıdır. Kurulu değilse test "atlandı" olarak raporlanır, başarılı sayılmaz. |

## Hızlı başlangıç

1. [Releases](https://github.com/duygusalbilal-cyber/MIT-ADALET/releases) sayfasından **UNREAL-GAME-FORGE-MIT-SETUP.exe** dosyasını indirip kurun. Kurulum yönetici yetkisi istemez.
2. İlk açılışta **Kontrol Merkezi** sisteminizi tarar: Unreal Engine, Visual Studio/MSVC, Windows SDK, Git, disk alanı.
3. **Kontrol Merkezi → MİT — GÖLGE HATTI → Bu oyunu seç** → **MİT Projesi** sayfası `C:\Projects\MIT-GAME` klasörünü tarar. Klasör yoksa **Yeni MİT projesi oluştur** düğmesini kullanın, ardından sırayla: 1. C++ derle → 2. IlkIz haritası oluştur → 3. Editor doğrulaması.
4. **Dosya Aktarma** → dosyalarınızı sürükleyip bırakın → **İncele ve planla** → **AKTARIMI BAŞLAT**.
5. **Derleme Merkezi** → **PAKETLE**.

Ayrıntılar: [Kullanım kılavuzu](docs/KULLANIM.md) · [Unreal entegrasyonu](docs/UNREAL-ENTEGRASYON.md) · [Şablonlar ve sistemler](docs/SABLONLAR.md) · [Uyumluluk matrisi](docs/UYUMLULUK.md) · [Bilinen sorunlar ve eksikler](docs/BILINEN-SORUNLAR.md)

## Kaynaktan derleme

```powershell
dotnet build UnrealGameForge.sln -c Release
dotnet run --project tests/Forge.Tests -c Release            # Unreal gerektirmeyen testler
dotnet run --project src/Forge.Desktop -c Release            # uygulama
.\tests\UnrealAutomation\run-e2e.ps1 -Engine "C:\Program Files\Epic Games\UE_5.9"   # gerçek Unreal testi
```

## Depo yapısı

```
src/Forge.Core        İş mantığı (UI'dan bağımsız): Domain, Text, Projects, Templates, Unreal, Import,
                      Backup, Health, Build, Git, Diagnostics, Processes, Storage, Updates
src/Forge.Desktop     WPF arayüzü (MVVM). İş mantığı içermez.
templates/modules     Unreal C++ modül şablonları (core, interaction, inventory, quest, dialogue, evidence, phone, health, npc, multiplayer, vehicle)
unreal/EditorScripts  Unreal Editor Python betikleri (forge_import.py, forge_create_map.py, forge_validate.py)
tests/Forge.Tests     Bağımsız test çalıştırıcı (+ --unreal-e2e gerçek motor testi)
tests/UnrealAutomation  Gerçek Unreal E2E betiği
packaging/            Inno Setup kurulum betiği
samples/MIT-GAME      MİT profiliyle üretilmiş örnek Unreal projesi (yalnızca kaynak; .uasset içermez)
docs/                 Kılavuzlar
```

Mimari kararlar için: [docs/MIMARI.md](docs/MIMARI.md)

## Lisans

MIT. Ayrıntılar [LICENSE](LICENSE) dosyasında. Unreal Engine, Epic Games'in ticari markasıdır. Bu proje Epic Games ile bağlantılı değildir. Üretilen oyunlar Unreal Engine EULA'sına tabidir.
