# Kullanım Kılavuzu

## 1. İlk açılış

Forge açıldığında bilgisayarınızı tarar ve **Kontrol Merkezi**'nde bir uygunluk raporu gösterir:

| Bileşen | Nasıl bulunur | Yoksa |
|---|---|---|
| Unreal Engine 5.x | `LauncherInstalled.dat`, `HKLM\SOFTWARE\EpicGames\Unreal Engine`, `HKCU\...\Builds` (kaynak derlemeleri), elle eklenen klasörler. Sürüm `Engine/Build/Build.version` dosyasından okunur. | Proje oluşturulabilir ama derleme, harita ve paketleme yapılamaz |
| Visual Studio + MSVC | `vswhere.exe` (`VC.Tools.x86.x64` bileşeni) | C++ derlenemez, paketlenemez |
| Windows SDK | `HKLM\SOFTWARE\Microsoft\Windows Kits\Installed Roots` | C++ derlenemez |
| Git / GitHub CLI | PATH | GitHub sayfası devre dışı kalır |
| RAM, GPU/VRAM, CPU, disk | Windows API ve kayıt defteri | Uyarı gösterilir |

Forge hiçbir şeyi izinsiz kurmaz. Eksik bir bileşen varmış gibi gösterilmez.

## 2. Yeni oyun oluşturma

**Yeni Oyun Oluştur** sayfasında şunları girersiniz: ad, tür (16 hazır tür), şablon, açıklama, ülke ve şehir, açık dünya, oyuncu modu, kamera, karakter, diller, grafik hedefi, harita düzeni ve sistemler.

**NASIL BİR OYUN YAPMAK İSTİYORSUN?** alanına uzun bir açıklama yazıp **Metni çözümle** düğmesine basabilirsiniz. Metin tanımlı anahtar kelimelerle eşleştirilir:

- "üçüncü şahıs", "görev", "envanter", "diyalog", "NPC", "araç" gibi kelimeler ilgili ayarı veya modülü seçer.
- "restoran", "gerçekçi şehir", "silah", "seslendirme" gibi hazır modülü olmayan istekler proje planına (`Docs/ProjectPlan.md`) **gereksinim** olarak yazılır. Bunlar üretilmiş gibi raporlanmaz.

Dışarıda hazırlanmış bir **JSON manifest** de içe aktarılabilir. Örnek: `samples/MIT-GAME/Docs/forge-manifest.json`.

**PROJE OLUŞTUR** sırasıyla şunları yapar:

1. Adı Unreal kurallarına göre normalleştirir (`MİT` → `MIT`, en fazla 20 karakter, ayrılmış adlar engellenir).
2. Klasör zaten varsa **sorar**; mevcut klasöre dokunmaz.
3. Dosyaları geçici bir klasörde üretir ve tek hamlede yerine taşır. Böylece yarım proje kalmaz.
4. (İsteğe bağlı) `Build.bat` ile `<Proje>Editor` hedefini derler.
5. (İsteğe bağlı) Unreal Editor ile `/Game/Maps/Main` haritasını oluşturur, kaydeder ve yeniden yükleyerek test eder.

Her adımın gerçek sonucu gösterilir. Çalıştırılamayan bir adım "Kontrol edilmedi" olarak kalır.

## 3. Dosya aktarma

Desteklenen kaynaklar: ZIP, klasör, `.uasset/.umap`, FBX, glTF/GLB, OBJ, PNG, JPG, EXR, TGA, WAV, OGG, FLAC, C++ (`.cpp/.h`), CSV, JSON, plugin (`.uplugin` içeren klasör), `.ini`.

- **Sınıflandırma yalnızca uzantıya dayanmaz.** `.uasset` dosyasında Unreal paket imzası aranır; sahte dosyalar reddedilir. FBX içinde iskelet ve animasyon düğümleri aranır: iskelet varsa Skeletal Mesh, yalnızca animasyon varsa Animation, ikisi de yoksa Static Mesh olarak sınıflandırılır.
- **Referanslar korunur:** `.uasset/.umap` dosyaları kaynaktaki `Content/` yapısıyla aynı yola kopyalanır. Kaynakta `Content/` yoksa uyarı verilir ve Editor'daki **Migrate** önerilir.
- **Hedef klasör tablodan düzenlenebilir.** Değiştirdikten sonra **Hedefleri yeniden denetle** düğmesine basın.
- FBX, görsel, ses ve CSV dosyaları Unreal Editor içinde `AssetImportTask` ile içe aktarılır. Editor gerekir.

İşlem şu sırayla ilerler: incele → doğrula → hedefle → çakışma → disk → SHA-256 → geçici alan → yedek → aktar → Unreal doğrulaması → kesinleştir.

- Her dosya işlemi yapılmadan önce günlüğe yazılır (write-ahead journal).
- Kopyalama akış tabanlıdır. İlerleme çubuğu gerçek aktarılan byte sayısını gösterir. Kopyalanan her dosyanın hash değeri kaynağınkiyle karşılaştırılır.
- Unreal Editor bir varlığı "oluşturdum" dese bile `.uasset` diskte yoksa aktarım başarısız sayılır.
- Herhangi bir hata olursa **tüm aktarım geri alınır**: eklenen dosyalar silinir, üzerine yazılanlar geri yüklenir, Editor'un hedef klasörlerde oluşturduğu her şey temizlenir.
- Program aktarım sırasında kapanırsa bir sonraki açılışta yarım işlem otomatik olarak geri alınır.
- Kesinleşmiş bir aktarım **Aktarım geçmişi** bölümünden sonradan da geri alınabilir.
- ZIP güvenliği şunları reddeder: `../` (ZIP Slip), mutlak yollar ve sürücü harfleri, sembolik bağlantılar, yinelenen girişler, aşırı sıkıştırma oranı (zip bombası) ve bozuk CRC.
- `.exe`, `.dll`, `.bat` ve `.ps1` dosyaları ile plugin içindeki ikili dosyalar **asla** aktarılmaz veya çalıştırılmaz.

## 4. Haritalar

Harita düzenleri: Boş, Test alanı, Gri kutu şehir, İç mekân, Araç test alanı, Görev test alanı, Açık dünya (World Partition, motorun OpenWorld şablonu). **Kırsal alan** ve **Orman** bu sürümde yoktur; arayüzde devre dışı görünürler.

"İstanbul" seçmek İstanbul'un modellendiği anlamına gelmez. Gri kutu şehir, küplerden oluşan bir yerleşim taslağıdır.

## 5. Derleme ve paketleme

**Derleme Merkezi** şu komutu çalıştırır: `RunUAT.bat BuildCookRun -build -cook -stage -package -archive -pak -platform=Win64 -clientconfig=<Development|Shipping>`. Build, Cook, Stage, Package ve Archive aşamaları ayrı ayrı izlenir.

Paketleme sonrasında şunlar denetlenir:

- Başlatıcı EXE
- `Binaries/Win64` altındaki gerçek oyun ikilisi
- `.pak/.utoc/.ucas` içerik dosyaları
- `Engine/` çalışma dosyaları
- 25 saniyelik başlangıç testi (`-nullrhi`). Bu test yalnızca oyunun açılıp hemen çökmediğini gösterir; oynanışı doğrulamaz.

Bir Unreal oyunu tek bir EXE değildir. Dağıtırken çıktı klasörünün tamamını verin.

## 6. Test Merkezi (proje sağlığı)

Dosya denetimleri anında yapılır: `.uproject` geçerliliği, motor eşleşmesi, modüller, Target.cs, plugin'ler, varsayılan harita, disk alanı, yazma izni, mimari ve son Unreal logundaki hatalar.

**Editor doğrulaması** Asset Registry üzerinden eksik referansları bulur, Blueprint'leri derler ve haritaları yükler. Çalıştırılana kadar bu satır **Kontrol edilmedi** olarak kalır. Hazır gösterilmez.

## 7. GitHub

İsteğe bağlıdır. Şu işlemleri yapabilirsiniz: `git init`, uzak depo ayarlama, commit, push, pull (yalnızca ileri sarma), dal oluşturma ve dal değiştirme. GitHub CLI kuruluysa Actions çalışmaları ve Release listesi de görüntülenir.

- Kimlik doğrulama Git Credential Manager ile yapılır. Forge jeton saklamaz.
- Adrese jeton gömülmesi reddedilir. Loglarda jetonlar maskelenir.
- **Zorla push hiçbir koşulda yapılmaz.**
- Yeni projelerde `.gitattributes` Git LFS kurallarıyla birlikte gelir.

## 8. Yedekler

**Tam yedek** her dosyanın SHA-256 değerini içeren bir ZIP dosyasıdır. Binaries, Intermediate, Saved ve DerivedDataCache yeniden üretilebildiği için yedeğe alınmaz.

**Geri yükleme** sırası şöyledir:

1. Yedeğin bütünlüğü doğrulanır.
2. Mevcut proje için otomatik güvenlik yedeği alınır.
3. Mevcut klasör silinmez; `<ad>.before-restore-<tarih>` adıyla kenara taşınır.

Her aktarımdan ve her modül eklemeden önce otomatik yedek alınır. Bu davranış Ayarlar'dan değiştirilebilir.

## 9. Hata raporları

**İşlem Geçmişi** sayfasında her işlemin başlangıç ve bitiş zamanı, hedefi, sonucu, hata kodları ve önerileri görünür. Seçilen işlemler ZIP rapor olarak dışa aktarılabilir. Raporda kullanıcı klasörü yolları ve erişim jetonları maskelenir.
