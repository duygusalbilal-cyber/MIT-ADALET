# Mimari

## Teknoloji seçimi: .NET 8 LTS + WPF

- **Uzun destek:** .NET 8 LTS sürümüdür. WPF, Windows masaüstünde en olgun XAML altyapısıdır.
- **Bağımlılık yok:** Uygulama hiçbir NuGet paketi kullanmaz. MVVM yardımcıları, test çalıştırıcı ve ZIP/SHA işlemleri .NET'in kendi kütüphaneleriyle yazıldı. Bu sayede tedarik zinciri riski en düşük düzeydedir.
- **Kendi çalışma zamanını içerir:** Kullanıcının ayrıca .NET kurması gerekmez.
- **WinUI 3 yerine WPF:** WinUI 3, Windows App SDK dağıtımı ve paketleme gerektirir. WPF ise tek klasörlük taşınabilir dağıtıma izin verir.

## Katmanlar

```
Forge.Desktop (UI, MVVM)          ← iş mantığı içermez; Forge.Core çağırır
   │
Forge.Core
   ├─ Domain         GameManifest, katalog (tür, şablon, modül, harita), destek seviyeleri, Loc (TR/EN)
   ├─ Text           Ad normalizasyonu, fikir metni çözümleyici (kurallı)
   ├─ Templates      Şablon kütüphanesi + @forge-if işlemcisi
   ├─ Projects       ProjectGenerator, ForgeProjectState, ForgeWorkflow (derle/harita/doğrula/paketle)
   ├─ Unreal         Motor keşfi, sistem taraması, Editor otomasyonu, UBT
   ├─ Import         Sınıflandırıcı, güvenli ZIP, SHA-256 akış kopyası, transactional importer
   ├─ Backup         Tam yedek / doğrulama / geri yükleme
   ├─ Health         Proje sağlık denetimi
   ├─ Build          BuildCookRun argümanları, aşama izleme, paket doğrulama
   ├─ Git            git / gh komut satırı sarmalayıcısı
   ├─ Diagnostics    Log çözümleyici (TR açıklamalar), işlem kaydı, rapor + maskeleme
   ├─ Processes      İptal edilebilir süreç çalıştırıcı
   ├─ Storage        Ayarlar ve proje kaydı
   └─ Updates        GitHub Releases + SHA-256 doğrulamalı güncelleme
```

İsteğe göre kuralları:

- Uzun işlemler `AppServices.RunAsync` ile arka planda çalışır. Aynı anda tek bir işlem yürür ve her işlem iptal edilebilir.
- Süreç çıktısı arayüze toplu olarak (200 ms aralıkla) aktarılır, böylece arayüz donmaz.
- Dosya yazımları atomiktir: önce geçici dosyaya yazılır, sonra yerine taşınır.
- Arayüzde "Kontrol edilmedi" durumu hiçbir zaman "Hazır" olarak gösterilmez.
