# MİT · İlk İz teslimat durumu

Bu sürüm Gölge Hattı'nın ilk İstanbul bölgesindeki C++ görev prototipidir. Hikâye, karakterler ve kuruluşlar kurgusaldır.

| Alan | Durum |
| --- | --- |
| Hedef | Unreal Engine 5.9.0, Win64 Development |
| Unreal varlığı | Content/Maps/IlkIz.umap, Unreal Editor Python API'siyle üretilmiş özgün prototip haritası |
| Akış | Elif'le görüşme, lokantada tanık ifadesi, bilet incelemesi, bulguyu bildirme, telefon, büroya yürüyüş, delil karşılaştırması ve iki son karar |
| Kayıt | Prototip görev adımı, karar ve oyuncu konumu. Otomatik tetikleme, F5 ve F9 |
| Kontroller | Klavye ve fare ile üçüncü şahıs hareketi. Temel kumanda girdileri tanımlı |
| Ses | Türkçe diyalog metni. Kayıtlı seslendirme sayısı 0 |
| Kurucu | Gömülü proje, SHA-256 doğrulaması, geçici dizinden kurulum, mevcut hedefi koruma ve kurulum günlüğü |
| Test kapsamı | Temiz kurulum, arşiv bütünlüğü, mevcut hedefi koruma ve paketli oyunda harita yükleme. Görev baştan sona girdilerle doğrulanmadı |
| Performans | Referans donanımda FPS, VRAM veya bellek bütçesi ölçümü yapılmadı |

Açık kalan üretim işi, İstanbul çevresinin son görsel tasarımı, animasyonlu karakterler ve yaşayan şehir, araç sürüşü ve trafik, lisanslı ses ve müzik, Sequencer sahneleri, dil ve grafik menüleri, harita ve envanter, bozuk kayıt kurtarma ve sonraki bölümlerdir. Bu sürümde model ve tabelalarda geçici varlıklar kullanılır. Bazı dünya tabelalarında Türkçe karakterlerin glifleri eksiktir.

GitHub Actions, kurucu ve manifest testini standart Windows çalıştırıcısında, Unreal paketleme ve açılış testini ise ayrı bir UE 5.9 çalıştırıcısında tanımlar. Motor kurulumuna proje dosyaları kopyalanmaz.
