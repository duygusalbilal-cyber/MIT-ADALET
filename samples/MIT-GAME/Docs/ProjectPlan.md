# MİT — Gölge Hattı — Proje Planı

Unreal proje adı: `MIT`  
Tür: İstihbarat ve casusluk temalı kurgu  
Şablon: Araştırma / Hikâye Başlangıç  
Kamera: Üçüncü şahıs  
Mekân: Türkiye / İstanbul  
Dil: oyun tr, ses tr, altyazı tr, en  
Bölüm: İstanbul — İlk İz  
Başlangıç haritası: /Game/Maps/IlkIz

## Karakterler

Karakter modelleri üretilmez. Her karakter için Skeletal Mesh ve animasyonlar Dosya Aktarma ile eklenmelidir.

- [ ] Mert Karahan: model EKSİK
- [ ] Elif Arslan: model EKSİK
- [ ] Baran Yılmaz: model EKSİK
- [ ] Selin Demir: model EKSİK
- [ ] Kemal Ersoy: model EKSİK
- [ ] Deniz Acar: model EKSİK

## Hedef ortamlar (gerçek 3D varlık gerektirir)

- [ ] İstanbul sokakları: EKSİK
- [ ] Türk restoranları: EKSİK
- [ ] Çay ocakları: EKSİK
- [ ] Apartmanlar: EKSİK
- [ ] Ofisler: EKSİK
- [ ] Araçlar: EKSİK
- [ ] Sokak mobilyaları: EKSİK
- [ ] Türkçe tabelalar: EKSİK
- [ ] Yaşayan şehir çevresi: EKSİK

## Kullanıcının oyun açıklaması

Üçüncü şahıs polisiye ve istihbarat macerası. Hikâye, karakterler ve kuruluşlar kurgusaldır.

## Projeye kaynak kodu eklenen sistemler

- **Çekirdek: karakter, kamera, GameMode, HUD, kayıt/yükleme** (uygulandı) — Üçüncü/birinci şahıs kamera, Enhanced Input (çalışma anında oluşturulur, .uasset gerekmez), F5/F9 hızlı kayıt.
- **Etkileşim sistemi** (uygulandı) — Kameradan iz düşümü, E / gamepad X ile etkileşim, IForgeInteractable arayüzü, toplanabilir eşya aktörü.
- **Envanter sistemi** (uygulandı) — Yığınlanan eşyalar, slot sınırı, değişim olayı, kayıt dosyasına yazılır.
- **Görev sistemi** (uygulandı) — GameInstance alt sistemi: başlat / ilerlet / tamamla / başarısız, kayıt dosyasına yazılır.
- **Diyalog ve altyazı** (uygulandı) — DataTable (CSV) veya satır içi replikler, HUD altyazısı, replikten görev başlatma.
- **Basit NPC ve AI Controller** (uygulandı) — NavMesh üzerinde rastgele dolaşma; etkileşim modülü varsa konuşulabilir NPC.
- **Delil sistemi** (uygulandı) — Delil toplama (GameInstance alt sistemi), iki delili karşılaştırma, kayıt dosyasına yazılır; toplanabilir aktörde EvidenceId.
- **Telefon sistemi** (uygulandı) — Rehber ve mesaj kutusu; T tuşu telefonu açar/kapatır, yeni mesaj HUD'da bildirilir, kayıt dosyasına yazılır.
- **Temel araç (Chaos Vehicles)** (deneysel) — C++ araç sınıfı ve girdiler üretilir. Sürülebilmesi için iskeletli bir araç modeli ve tekerlek ayarı SİZİN tarafınızdan eklenmelidir.

## Henüz üretilmeyen / yapılacak gereksinimler

- [ ] Sinematik kamera ve Sequencer sahneleri: hazır modül yok
- [ ] Karakter animasyonları: kullanıcının Skeletal Mesh ve animasyonları gerekir
- [ ] Mini harita, grafik ayarları ve ses ayarları menüleri: bu sürümde modül yok
- [ ] İstanbul çevresi (sokaklar, restoranlar, çay ocakları, apartmanlar, tabelalar): gerçek 3D varlıklar gerekir; yalnızca gri kutu taslak üretilebilir
- [ ] Yaşayan şehir (kalabalık, trafik): üretilmez

## Önemli

- Karakter, şehir, araç modelleri ve sesler otomatik üretilmez; Dosya Aktarma ile eklenmelidir.
- Harita `Content/Maps/IlkIz.umap` Editor otomasyonuyla oluşturulur; oluşturulana kadar oyun paketlenemez.
