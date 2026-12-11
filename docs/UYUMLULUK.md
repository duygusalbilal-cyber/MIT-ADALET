# Uyumluluk Matrisi

## Unreal Engine sürümleri

| Sürüm | Destek | Gerçek motorla test edildi mi? |
|---|---|---|
| UE 4.x | Desteklenmez | — |
| UE 5.0 | Desteklenmez (`EngineIncludeOrderVersion.Latest` yok) | — |
| UE 5.1 – 5.8 | Üretilen kod 5.1+ API'lerine göre yazıldı (Enhanced Input, `TObjectPtr`, `BuildSettingsVersion.Latest`) | **Hayır** |
| UE 5.9 (ilk hedef) | Aynı | **Hayır.** Geliştirme ortamında Unreal Engine ve Windows yoktu. |

Forge, gerçek bir derleme yapılana kadar her motor sürümünü **"doğrulanmadı"** olarak gösterir. İlk gerçek doğrulama için `tests/UnrealAutomation/run-e2e.ps1` betiğini UE 5.9 kurulu bir makinede çalıştırın ve sonucu bu tabloya işleyin.

## Dosya biçimleri

| Biçim | Yöntem | Hedef (öneri) | Not |
|---|---|---|---|
| .uasset / .umap | Kopyalama | Kaynaktaki `Content/…` yolu korunur | Paket imzası (`0x9E2A83C1`) doğrulanır. Content yapısı yoksa referanslar kırılabilir; Migrate önerilir. |
| FBX | Editor içe aktarma | Characters/…/Meshes, …/Animations, Meshes | İçerik taramasıyla Skeletal/Static/Animation ayrımı yapılır. Animasyon için iskelet gerekir. |
| glTF / GLB | Editor içe aktarma (Interchange) | Meshes | UE 5.1+ |
| OBJ | Editor içe aktarma | Meshes | |
| PNG, JPG, EXR, TGA, HDR, BMP | Editor içe aktarma | Textures | |
| WAV, OGG, FLAC | Editor içe aktarma | Audio (Voice) | MP3 desteklenmez; WAV'a dönüştürün. |
| CSV | Editor içe aktarma → DataTable | Data | Satır yapısı gerekir (ör. ForgeDialogueLine). |
| JSON | Kopyalama | Content/Data/Raw | Pakete dahil edilmez. |
| .cpp / .h | Kopyalama | Source/<Proje>/Private, Public | Derleme gerekir. |
| .uplugin klasörü | Kopyalama | Plugins/<Ad>/ | Binaries ve Intermediate alınmaz. Kaynaktan derlenir. |
| .ini | Kopyalama | Config | Üzerine yazılmadan önce yedeklenir. |
| ZIP | Güvenli açma, ardından her giriş ayrı sınıflandırılır | — | ZIP Slip, sembolik bağlantı ve zip bombası korumaları vardır. |
| .exe, .dll, .bat, .ps1, .msi, .uproject | **Reddedilir** | — | |

## Windows ve araçlar

| Bileşen | Gereksinim |
|---|---|
| Windows | 10 1809+ / 11, x64 |
| .NET | Kurulum kendi çalışma zamanını içerir (self-contained). Ayrı kurulum gerekmez. |
| Visual Studio | 2022, "C++ ile oyun geliştirme" iş yükü (C++ projeleri ve paketleme için) |
| Git | İsteğe bağlı (GitHub sayfası için). Büyük varlıklar için Git LFS önerilir. |
