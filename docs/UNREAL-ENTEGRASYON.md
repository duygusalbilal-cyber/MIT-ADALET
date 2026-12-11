# Unreal Engine Entegrasyon Kılavuzu

## Güvenlik kuralı: motor klasörüne dokunulmaz

- Forge, Unreal Engine'in kurulu olduğu klasöre **hiçbir dosya yazmaz.** Motor klasöründen yalnızca okuma yapar: `Build.version`, `Binaries`, `Plugins` listesi.
- Proje dosyaları kullanıcının seçtiği proje klasöründe tutulur. Plugin'ler projenin kendi `Plugins/` klasörüne kopyalanır.
- Motor kaynak dosyalarında değişiklik gerektiren hiçbir çözüm kullanılmaz.

## Kullanılan Unreal araçları

| İşlem | Araç |
|---|---|
| C++ derleme | `Engine/Build/BatchFiles/Build.bat <Proje>Editor Win64 Development -Project=… -WaitMutex` |
| VS çözümü | `Build.bat -projectfiles -project=… -game` |
| Editor otomasyonu | `UnrealEditor-Cmd.exe <proje>.uproject -run=pythonscript -script=<betik> -unattended -nullrhi -stdout` |
| Varlık içe aktarma | `unreal.AssetImportTask` + `AssetTools.import_asset_tasks` (FBX için `FbxImportUI`, CSV için `CSVImportFactory`). UE 5.x'te Interchange etkinse FBX ve glTF Interchange üzerinden işlenebilir. |
| Harita | `LevelEditorSubsystem.new_level` / `new_level_from_template("/Engine/Maps/Templates/OpenWorld")`, `EditorActorSubsystem.spawn_actor_from_class`, `save_current_level`, `load_level` |
| Doğrulama | `AssetRegistry.get_dependencies`, `BlueprintEditorLibrary.compile_blueprint`, `load_level` |
| Paketleme | `RunUAT.bat BuildCookRun …` |

Betikler projeye `Scripts/Forge/` altında kopyalanır. Parametreler `FORGE_JOB` ortam değişkenindeki JSON dosyasıyla gönderilir, sonuçlar `FORGE_RESULT` dosyasından okunur. Betik sonuç yazmazsa veya `"ok": false` döndürürse iş başarısız sayılır. Editor çıktısı `Saved/Forge/Jobs/<id>/editor.log` dosyasına kaydedilir.

Proje Unreal Editor'da açıkken otomasyon çalıştırılmaz.

## Üretilen proje

```
MIT/
  MIT.uproject                 FileVersion 3, EngineAssociation, Modules, Plugins (EnhancedInput, PythonScriptPlugin*, EditorScriptingUtilities*)
  Config/DefaultEngine.ini     GameDefaultMap, GlobalDefaultGameMode=/Script/MIT.MITGameMode, GameInstanceClass, render ayarları
  Config/DefaultGame.ini       ProjectID, ProjectName, sürüm, MapsToCook, CulturesToStage
  Config/DefaultInput.ini      Enhanced Input sınıfları
  Source/MIT.Target.cs, MITEditor.Target.cs   BuildSettingsVersion.Latest, EngineIncludeOrderVersion.Latest
  Source/MIT/MIT.Build.cs      seçilen modüllere göre bağımlılıklar
  Source/MIT/Public|Private    GameMode, PlayerController, Character, GameInstance, SaveGame, HUD + modüller
  Content/ Plugins/ Scripts/Forge/ Docs/ProjectPlan.md  forge.project.json
```
\* yalnızca Editor hedefinde.

- **Girdi:** Enhanced Input eylemleri ve eşleme bağlamı C++ içinde çalışma anında oluşturulur. Bu yüzden proje `.uasset` girdi varlığı olmadan oynanabilir. Kendi IMC'nizi `DefaultMappingContext` alanına atayabilirsiniz.
- **Görsel:** Karakter ve NPC'ler motorun `/Engine/BasicShapes/Cylinder` şekliyle gösterilir. İnsan modeli yoktur; kendi Skeletal Mesh'inizi aktarıp atamanız gerekir.
- **HUD:** Canvas ile çizilir: altyazı, etkileşim istemi ve nişangâh. UMG varlığı gerektirmez.

## Koşullu kod üretimi

Unreal Header Tool, `UCLASS/UPROPERTY` çevresinde özel `#if` bloklarını kabul etmez. Bu yüzden modül koşulları C++ önişlemcisinde değil, Forge'un şablon işlemcisinde çözülür (`// @forge-if inventory` … `// @forge-endif`). Üretilen kaynakta koşul işareti kalmaz. Testler bunu her kombinasyon için denetler.

## Var olan projeye modül ekleme

**Oyun Sistemleri** sayfası şu sırayla çalışır:

1. Otomatik yedek alır.
2. `forge.project.json` dosyasındaki hash değerleriyle karşılaştırır:
   - Forge'un ürettiği ve **sizin değiştirmediğiniz** dosyaları günceller.
   - Değiştirdiğiniz dosyaları **ezmez**. Yanlarına `.forge-new` uzantılı bir öneri dosyası yazar ve bunu çakışma olarak bildirir.
3. Eksik plugin girdilerini `.uproject` dosyasına ekler.

Ardından projeyi yeniden derlemeniz gerekir.

## Gerçek motorla uçtan uca test

```powershell
.\tests\UnrealAutomation\run-e2e.ps1 -Engine "C:\Program Files\Epic Games\UE_5.9" -Work D:\ForgeE2E
```

Test şu adımları çalıştırır: proje üret → C++ derle → harita oluştur ve yükleme testi → PNG içe aktar (Editor) → Editor doğrulaması → Win64 Development paketle → paket doğrula → başlatma testi.

Sonuç `unreal-e2e.xml` dosyasına (JUnit biçimi) yazılır. GitHub Actions'ta bu iş yalnızca `self-hosted, windows, unreal` etiketli bir runner'da ve `UNREAL_RUNNER=true` depo değişkeni tanımlıysa çalışır.
