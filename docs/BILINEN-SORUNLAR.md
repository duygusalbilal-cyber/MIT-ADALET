# Bilinen Sorunlar, Eksikler ve Doğrulanmamış Alanlar

Bu belge, istenen her özelliğin bu sürümdeki gerçek durumunu dürüstçe listeler.

## Doğrulanmamış (kod var, gerçek ortamda çalıştırılmadı)

1. **Üretilen C++ kodu hiçbir UE sürümüyle derlenmedi.** Geliştirme ortamında Unreal Engine ve MSVC yoktu. Kod UE 5.1+ API'lerine göre yazıldı ve otomatik tutarlılık testlerinden geçiyor. Yine de API imza farkları veya UHT kuralları nedeniyle ilk derlemede düzeltme gerekebilir.
2. **Editor Python betikleri gerçek Editor'da çalıştırılmadı.** Özellikle şu noktalar sürüme göre farklılık gösterebilir:
   - `FbxImportUI` seçenekleri: UE 5.5+ sürümlerinde Interchange FBX içe aktarımını devralırsa bu seçenekler yok sayılabilir ve varlık adı farklı oluşabilir. Bu durumda Forge aktarımı **başarısız sayar ve geri alır.** Başarılı gibi göstermez.
   - Commandlet modunda `LevelEditorSubsystem.new_level/load_level` davranışı.
   - `NavMeshBoundsVolume` fırça boyutu.
3. **WPF arayüzü bu ortamda derlenemedi.** Linux'ta WPF hedefleme paketi yoktu. Görünüm modelleri WPF imzalarına uygun saplamalarla tip denetiminden geçti. Asıl derleme ve pencere/sayfa duman testi GitHub Actions'ta (windows-latest) çalışır.
4. **Setup EXE ve taşınabilir ZIP** yalnızca GitHub Actions'ta üretilir. Bu yanıt hazırlanırken CI sonucu görülemedi.

## Bu sürümde olmayan özellikler

| İstenen | Durum |
|---|---|
| Blueprint / Data Asset / Input Mapping Context **üretimi** | Yok. Menüde devre dışı. Girdiler C++ içinde çalışma anında oluşturulur. Blueprint derleme denetimi Test Merkezi'nde var. |
| Retarget, Animation Blueprint üretimi | Yok. Editor'da elle yapılmalı. |
| Ana menü, grafik/ses ayar menüsü, mini harita | Yok. Seçilirse proje planına gereksinim olarak yazılır. |
| Kırsal alan ve orman haritası | Yok. Landscape ve bitki varlıkları gerekir. |
| Gerçek şehir modeli / coğrafi veri | Yok. Gri kutu şehir taslağı var. |
| Çok oyunculu: lobi, oturum, sunucu | Yok. Yalnızca replikasyon iskeleti var (deneysel). |
| Sürülebilir araç | Kod var (deneysel). İskeletli araç modeli kullanıcıdan gelmeli. |
| Artımlı yedek | Yok. Tam yedek ve doğrulama var. |
| İnsan karakter modeli / animasyon üretimi | Yok ve bilinçli olarak yapılmaz. Yer tutucu silindir kullanılır. |
| Lisanslı hazır karakter paketi | Dahil değil. |
| Editor içinde GitHub OAuth akışı | Yok. Git Credential Manager kullanılır. |
| Linux / macOS | Yok. Yalnızca Windows. |

## Bilinen kısıtlar

- Unreal oyunlarını paketlemek uzun sürer. İlk paketleme shader derlemesiyle birlikte 30 dakikayı geçebilir. İşlem iptal edilebilir.
- Varlık Kütüphanesi'ndeki tür sütunu adlandırma kuralından tahmin edilir (SK_, SM_, T_…). Gerçek tür için Editor gerekir.
- Proje Editor'da açıkken otomasyon reddedilir. Kontrol pencere başlığına göre yapılır, bu yüzden yaklaşıktır.
- Kayıt/yükleme (F5/F9) farklı bir haritaya geçiş yapmaz. Kayıt başka haritadaysa konum uygulanmaz ve bu durum loglanır.
- Dil değiştirildiğinde ana pencere yeniden oluşturulur. Açık formlardaki girilmemiş veriler kaybolabilir.
