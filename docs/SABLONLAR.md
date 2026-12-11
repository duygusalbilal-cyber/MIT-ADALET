# Oyun Şablonları ve Sistemler

## Başlangıç şablonları

| Şablon | Kamera | Varsayılan sistemler | Harita | Durum |
|---|---|---|---|---|
| Üçüncü Şahıs Başlangıç | 3. şahıs (kamera kolu) | etkileşim | test alanı | uygulandı |
| Birinci Şahıs Başlangıç | göz hizası | etkileşim | test alanı | uygulandı |
| Araştırma / Hikâye Başlangıç | 3. şahıs | etkileşim, envanter, görev, diyalog, NPC | test alanı | uygulandı |
| Açık Dünya Başlangıç | 3. şahıs | etkileşim, envanter, görev, NPC | World Partition (OpenWorld şablonu) | uygulandı |
| Araç Başlangıç | 3. şahıs | araç | araç test alanı | **deneysel**: araç modeli sizden gelmeli |

"Uygulandı" ifadesi, kaynak kodunun üretilip projeye bağlandığı ve tutarlılık testlerinin geçtiği anlamına gelir. Gerçek UE 5.x derlemesi ve PIE testi için [Uyumluluk](UYUMLULUK.md) belgesine bakın.

## 16 oyun türü

Açık dünya, Polisiye/dedektif, İstihbarat/casusluk kurgusu, 3. şahıs aksiyon, 1. şahıs aksiyon, Battle Royale, Korku, Hayatta kalma, Yarış, Araç simülasyonu, Şehir simülasyonu, Hikâye macera, Rol yapma, Spor, Strateji, Tamamen özel.

Her tür bir şablonla ve önerilen modüllerle eşleşir. Tür seçmek o türün bütün mekaniklerini üretmez. Eksik kalan mekanikler arayüzde not olarak gösterilir, örneğin "Battle Royale: daralan alan, eşleştirme ve sunucu altyapısı üretilmez".

## Oyun sistemleri (modüller)

| Modül | Dosyalar | Bağımlılık | Test senaryoları (module.json) |
|---|---|---|---|
| core | GameMode, PlayerController, Character, GameInstance, SaveGame, HUD | Core, CoreUObject, Engine, InputCore, EnhancedInput | WASD/fare/zıplama; F5 kaydet / F9 yükle |
| interaction | IForgeInteractable, ForgeInteractionComponent, ForgePickupActor | core | Bakınca istem; E ile al |
| inventory | ForgeInventoryComponent (FForgeItemStack) | core | Ekle/çıkar/slot sınırı; kayıtta korunur |
| quest | ForgeQuestSubsystem (GameInstanceSubsystem) | core | Başlat / ilerlet / tamamla; kayıtta korunur |
| dialogue | ForgeDialogueComponent (FForgeDialogueLine: FTableRowBase) | core | E ile konuş, altyazı, CSV'den DataTable |
| health | ForgeHealthComponent (replike) | core | ApplyDamage, ölüm olayı |
| npc | ForgeNPCCharacter, ForgeNPCAIController | AIModule, NavigationSystem | NavMesh'te dolaşma; konuşurken durma |
| multiplayer | (yalnızca replikasyon bayrakları) | health | 2 oyunculu PIE (deneysel) |
| vehicle | ForgeVehiclePawn (AWheeledVehiclePawn) | ChaosVehicles + ChaosVehiclesPlugin | Araç modeli atandıktan sonra (deneysel) |
| main-menu, settings-menu, minimap | — | — | **bu sürümde yok** (arayüzde devre dışı) |

Diyalog CSV biçimi (satır yapısı `/Script/<Proje>.ForgeDialogueLine`):

```csv
Name,Speaker,Line,Next,Duration,QuestToStart
Intro,"Komiser","Hoş geldin. İlk ipucunu bul.",Intro2,4,FindClues
Intro2,"Komiser","Çabuk ol!",,3,
```

## Örnek: MİT

`samples/MIT-GAME/` klasöründe şu tanımla üretilmiş bir proje bulunur: tür polisiye/istihbarat, şablon Araştırma, 3. şahıs kamera, mekân İstanbul, dil Türkçe ve ek modül olarak sağlık. Klasör yalnızca kaynak ve yapılandırma içerir. Harita, ilk açılışta Editor otomasyonuyla oluşturulmalıdır.
