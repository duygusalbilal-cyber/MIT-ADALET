# Teslimat Raporu — Unreal Game Forge MİT Edition

Depo: `duygusalbilal-cyber/MIT-ADALET` · Dal: `codex/unreal-game-forge-mit` (`codex/ilk-iz` dalının ucu `74231ff` üzerine eklendi; geçmiş değiştirilmedi, zorla push yapılmadı).

## Depo incelemesi (başlangıç durumu)

| Bulgu | Doğrulama |
|---|---|
| Dallar | Yalnızca `codex/ilk-iz` (aynı zamanda varsayılan dal) |
| Commit'ler | `ef4a156` İlk İz prototipi eklendi → `fa53dc2` düzeltmeler → `74231ff` "clear MIT-ADALET repository files" |
| Dosyalar silinmiş mi? | **Evet, doğrulandı.** `74231ff` 22 dosyayı sildi; dalın ucunda dosya yok. |
| Eski dosyalar geri yüklendi mi? | **Hayır.** Yalnızca uygulama içinden, kullanıcı onayıyla, boş bir yerel klasöre çıkarılabilir. |

## Test durumu

Kısaltmalar: ✅ GEÇTİ · ❌ KALDI · **YAPILMADI** · **EKSİK** (özellik yok)

| # | Test | Ortam | Sonuç |
|---|---|---|---|
| 1 | Uygulama açılıyor mu? | GitHub Actions windows-latest, UI duman testi (TR+EN, tüm sayfalar, bağlama hatası = başarısızlık) | CI sonucuna bakın* |
| 2 | Unreal Engine algılanıyor mu? | Kod + birim testleri (Build.version, LauncherInstalled.dat). Kullanıcının bilgisayarında UE 5.9.0 bulundu (ekran görüntüsü, önceki sürüm). | ✅ (gerçek makinede 1 kez görüldü) |
| 3 | UE 5.9 seçilebiliyor mu? | Arayüz | ✅ (kullanıcı ekran görüntüsü) |
| 4 | Yeni oyun oluşturulabiliyor mu? | Birim/entegrasyon testi | ✅ |
| 5 | MİT profili yükleniyor mu? | Birim testi | ✅ |
| 6 | Geçerli `.uproject` üretiliyor mu? | Birim testi (JSON, modül, plugin) | ✅ |
| 7 | Proje Unreal Editor'da açılıyor mu? | Gerçek UE | **YAPILMADI** |
| 8 | ZIP aktarılabiliyor mu? | Entegrasyon testi | ✅ |
| 9 | Bozuk ZIP reddediliyor mu? | Güvenlik testleri (CRC, ZIP Slip, sembolik bağlantı, zip bombası) | ✅ |
| 10 | Dosyalar doğru sınıflandırılıyor mu? | Birim testi (içerik imzası, FBX düğümleri, alt tür) | ✅ |
| 11 | Asset import tamamlanıyor mu? | Gerçek UE Editor | **YAPILMADI** (sahte Editor yanıtıyla geri alma test edildi ✅) |
| 12 | Content Browser varlıkları görüyor mu? | Gerçek UE | **YAPILMADI** |
| 13 | C++ modülleri derleniyor mu? | Gerçek UE + MSVC | **YAPILMADI** |
| 14 | Blueprint üretimi çalışıyor mu? | — | **EKSİK** (Blueprint üretimi yok) |
| 15 | Harita açılıyor mu? | Gerçek UE | **YAPILMADI** |
| 16 | Yedekleme çalışıyor mu? | Entegrasyon testi (oluştur, doğrula, kurcalama tespiti, geri yükle) | ✅ |
| 17 | Geri alma çalışıyor mu? | Entegrasyon testi (hata, çökme kurtarma, sonradan geri alma) | ✅ |
| 18 | Hata kontrolü çalışıyor mu? | Birim testi (statik denetimler + otomatik düzeltmeler) | ✅ (Editor tarafı **YAPILMADI**) |
| 19 | Win64 paketleme çalışıyor mu? | Gerçek UE | **YAPILMADI** |
| 20 | EXE açılıyor mu? (oyun) | Gerçek UE | **YAPILMADI** |
| 21 | GitHub entegrasyonu | Kod; birim testi (jeton maskeleme). Gerçek push uygulamadan | **YAPILMADI** |
| 22 | Projeler kapanıp açılınca korunuyor mu? | settings.json kalıcılığı (kod) | Kısmen (uçtan uca **YAPILMADI**) |
| 23 | Türkçe karakterler doğru mu? | Ad normalizasyonu testleri; C++ kaynakları UTF-8 BOM; UI ekran görüntüsü | ✅ |
| 24 | Büyük dosyada arayüz donuyor mu? | 48 MB akış kopyası testi (gerçek bayt ilerlemesi); UI arka plan iş parçacığı | ✅ çekirdek / UI ölçümü **YAPILMADI** |
| 25 | Kurulum temiz Windows'ta çalışıyor mu? | CI: sessiz kurulum + kaldırma (runner temiz sayılmaz) | CI sonucuna bakın* |

\* Sonuçlar GitHub Actions "MİT Edition CI" çalışmasında ve `Test-Reports` yapıtında.

Gerçek Unreal testlerini çalıştırmak için (UE 5.9 + Visual Studio 2022 kurulu bilgisayarda):

```powershell
.\tests\UnrealAutomation\run-e2e.ps1 -Engine "C:\Users\PC\Epic Games\UE_5.9" -Work C:\ForgeE2E
```

Bu komut sırasıyla şunları yapar: MİT profilinden proje üretir, C++ derler, IlkIz haritasını oluşturup yeniden yükler, PNG içe aktarır, Editor doğrulamasını çalıştırır, Win64 paketler ve oyunu başlatma testinden geçirir. Sonuç `unreal-e2e.xml` dosyasına yazılır.

## Özellik durumu

| İstenen | Durum |
|---|---|
| Oyun seçme merkezi, MİT varsayılan profili, başka oyun ekleme | Var |
| MİT profili (karakterler, mekanikler, ortamlar, IlkIz, UE 5.9.0) | Var |
| Mevcut projeyi tarama: Kurulu / Eksik / Uyumsuz / Test edilmedi / Hatalı | Var (derlenmeyen kod "Kurulu" sayılmaz) |
| `C:\Projects\MIT-GAME` algılama, yoksa bildirme + yeni proje / onaylı prototip geri yükleme | Var |
| Delil sistemi, telefon sistemi (C++ modülleri) | Var (derlenmedi) |
| Etkileşim, envanter, görev, diyalog/altyazı, kayıt, NPC, sağlık modülleri | Var (derlenmedi) |
| Araç kontrolü | Deneysel (araç modeli kullanıcıdan) |
| Sinematik kamera / Sequencer, mini harita, grafik ve ses ayar menüleri, ana menü | **EKSİK** |
| Blueprint oluşturma/düzenleme, Input Mapping Context varlığı üretimi | **EKSİK** (girdiler C++ içinde çalışma anında) |
| Retarget, animasyon Blueprint | **EKSİK** |
| Level Streaming yönetimi | **EKSİK** (World Partition açık dünya şablonu var) |
| Karakter modelleri, İstanbul ortamları | Üretilmez; kullanıcı varlıkları aktarılmalı. Yer tutucu silindir "tamamlandı" sayılmaz; tarayıcı modeli **Eksik** gösterir. |
| Hata kontrolü: kategori, önem, log, öneri, otomatik düzeltme uygunluğu | Var. Güvenli düzeltmeler: varsayılan harita, Python eklentisi. Onaylı: motor sürümü bağlama. Hepsi yedekli. |
| Aynı ad farklı içerik → SHA-256 karşılaştırması | Var (aynıysa atlanır, farklıysa onay) |
| Setup EXE / Portable ZIP | CI'da üretilir: `UNREAL-GAME-FORGE-MIT-SETUP.exe`, `UNREAL-GAME-FORGE-MIT-PORTABLE.zip` |
| Ekran görüntüleri | CI'da otomatik ekran görüntüsü alınmıyor. Kullanıcının paylaştığı görüntü bir önceki sürüme aittir. **YAPILMADI** |
