namespace Forge.Core.Domain;

/// <summary>Bir özelliğin bu sürümdeki gerçek durumu. Arayüz bunu gizlemez.</summary>
public enum SupportLevel
{
    /// <summary>Kaynak kodu üretilir ve projeye bağlanır.</summary>
    Implemented,
    /// <summary>Kod üretilir ama kullanıcı varlığı (ör. araç modeli) olmadan oynanamaz.</summary>
    Experimental,
    /// <summary>Bu sürümde yok; yalnızca proje planına gereksinim olarak yazılır.</summary>
    NotImplemented,
}

public sealed record ModuleInfo(
    string Id, string NameTr, string NameEn, SupportLevel Support,
    string[] DependsOn, string[] UnrealModules, string[] Plugins, string NoteTr, string NoteEn)
{
    public string Name => Loc.T(NameTr, NameEn);
    public string Note => Loc.T(NoteTr, NoteEn);
}

public static class ModuleCatalog
{
    public const string Core = "core";

    public static readonly IReadOnlyList<ModuleInfo> All = new List<ModuleInfo>
    {
        new(Core, "Çekirdek: karakter, kamera, GameMode, HUD, kayıt/yükleme", "Core: character, camera, GameMode, HUD, save/load",
            SupportLevel.Implemented, [], ["Core", "CoreUObject", "Engine", "InputCore", "EnhancedInput"], [],
            "Üçüncü/birinci şahıs kamera, Enhanced Input (çalışma anında oluşturulur, .uasset gerekmez), F5/F9 hızlı kayıt.",
            "Third/first person camera, Enhanced Input built at runtime (no .uasset needed), F5/F9 quick save."),
        new("interaction", "Etkileşim sistemi", "Interaction system", SupportLevel.Implemented, [Core], [], [],
            "Kameradan iz düşümü, E / gamepad X ile etkileşim, IForgeInteractable arayüzü, toplanabilir eşya aktörü.",
            "Camera line trace, E / gamepad X to interact, IForgeInteractable interface, pickup actor."),
        new("inventory", "Envanter sistemi", "Inventory system", SupportLevel.Implemented, [Core], [], [],
            "Yığınlanan eşyalar, slot sınırı, değişim olayı, kayıt dosyasına yazılır.",
            "Stacked items, slot limit, change event, persisted in save game."),
        new("quest", "Görev sistemi", "Quest system", SupportLevel.Implemented, [Core], [], [],
            "GameInstance alt sistemi: başlat / ilerlet / tamamla / başarısız, kayıt dosyasına yazılır.",
            "GameInstance subsystem: start / progress / complete / fail, persisted in save game."),
        new("dialogue", "Diyalog ve altyazı", "Dialogue and subtitles", SupportLevel.Implemented, [Core], [], [],
            "DataTable (CSV) veya satır içi replikler, HUD altyazısı, replikten görev başlatma.",
            "DataTable (CSV) or inline lines, HUD subtitles, start quest from a line."),
        new("health", "Sağlık ve hasar", "Health and damage", SupportLevel.Implemented, [Core], [], [],
            "Replike edilen sağlık, Unreal hasar olaylarına bağlı, ölüm olayı.",
            "Replicated health bound to Unreal damage events, death event."),
        new("npc", "Basit NPC ve AI Controller", "Simple NPC and AI Controller", SupportLevel.Implemented, [Core], ["AIModule", "NavigationSystem"], [],
            "NavMesh üzerinde rastgele dolaşma; etkileşim modülü varsa konuşulabilir NPC.",
            "Random wandering on NavMesh; talkable NPC if interaction is enabled."),
        new("evidence", "Delil sistemi", "Evidence system", SupportLevel.Implemented, [Core, "interaction"], [], [],
            "Delil toplama (GameInstance alt sistemi), iki delili karşılaştırma, kayıt dosyasına yazılır; toplanabilir aktörde EvidenceId.",
            "Evidence collection (GameInstance subsystem), comparing two pieces, saved; EvidenceId on pickup actor."),
        new("phone", "Telefon sistemi", "Phone system", SupportLevel.Implemented, [Core], [], [],
            "Rehber ve mesaj kutusu; T tuşu telefonu açar/kapatır, yeni mesaj HUD'da bildirilir, kayıt dosyasına yazılır.",
            "Contacts and inbox; T toggles the phone, new messages notify on HUD, saved."),
        new("multiplayer", "Çok oyunculu iskelet", "Multiplayer skeleton", SupportLevel.Experimental, [Core, "health"], [], [],
            "Karakter hareketi ve sağlık replike edilir. Lobi, oturum bulma ve sunucu kurulumu YOK.",
            "Character movement and health replicate. No lobby, session search or server setup."),
        new("vehicle", "Temel araç (Chaos Vehicles)", "Basic vehicle (Chaos Vehicles)", SupportLevel.Experimental, [Core], ["ChaosVehicles", "PhysicsCore"], ["ChaosVehiclesPlugin"],
            "C++ araç sınıfı ve girdiler üretilir. Sürülebilmesi için iskeletli bir araç modeli ve tekerlek ayarı SİZİN tarafınızdan eklenmelidir.",
            "C++ vehicle class and input are generated. You must supply a skeletal vehicle mesh and wheel setup to drive it."),
        new("main-menu", "Ana menü", "Main menu", SupportLevel.NotImplemented, [], [], [], "Bu sürümde yok.", "Not in this version."),
        new("settings-menu", "Grafik/ses ayar menüsü", "Graphics/audio settings menu", SupportLevel.NotImplemented, [], [], [], "Bu sürümde yok.", "Not in this version."),
        new("minimap", "Harita ve mini harita", "Map and minimap", SupportLevel.NotImplemented, [], [], [], "Bu sürümde yok.", "Not in this version."),
    };

    public static ModuleInfo? Find(string id) => All.FirstOrDefault(m => m.Id == id);

    /// <summary>Bağımlılıkları ekleyerek modül listesini sıralı biçimde çözer. Uygulanmamış modülleri ayırır.</summary>
    public static (List<string> Resolved, List<string> Rejected) Resolve(IEnumerable<string> requested)
    {
        var resolved = new List<string>();
        var rejected = new List<string>();
        void Visit(string id, HashSet<string> stack)
        {
            if (resolved.Contains(id)) return;
            var m = Find(id);
            if (m is null || m.Support == SupportLevel.NotImplemented) { if (!rejected.Contains(id)) rejected.Add(id); return; }
            if (!stack.Add(id)) throw new InvalidOperationException($"Modül döngüsü: {id}");
            foreach (var d in m.DependsOn) Visit(d, stack);
            stack.Remove(id);
            resolved.Add(id);
        }
        Visit(Core, new HashSet<string>());
        foreach (var r in requested) Visit(r, new HashSet<string>());
        return (resolved, rejected);
    }
}

public sealed record TemplateInfo(string Id, string NameTr, string NameEn, CameraMode Camera, string[] DefaultModules,
    string DefaultMap, SupportLevel Support, string NoteTr, string NoteEn)
{
    public string Name => Loc.T(NameTr, NameEn);
    public string Note => Loc.T(NoteTr, NoteEn);
}

public sealed record GenreInfo(string Id, string NameTr, string NameEn, string TemplateId, string[] SuggestedModules, string NoteTr, string NoteEn)
{
    public string Name => Loc.T(NameTr, NameEn);
    public string Note => Loc.T(NoteTr, NoteEn);
}

public sealed record MapLayoutInfo(string Id, string NameTr, string NameEn, SupportLevel Support, bool WorldPartition, string NoteTr, string NoteEn)
{
    public string Name => Loc.T(NameTr, NameEn);
    public string Note => Loc.T(NoteTr, NoteEn);
}

public static class GameCatalog
{
    public static readonly IReadOnlyList<TemplateInfo> Templates = new List<TemplateInfo>
    {
        new("third-person", "Üçüncü Şahıs Başlangıç", "Third Person Starter", CameraMode.ThirdPerson, ["interaction"], "test-arena", SupportLevel.Implemented,
            "Kamera kolu, Enhanced Input, etkileşim, test alanı haritası.", "Spring arm camera, Enhanced Input, interaction, test arena map."),
        new("first-person", "Birinci Şahıs Başlangıç", "First Person Starter", CameraMode.FirstPerson, ["interaction"], "test-arena", SupportLevel.Implemented,
            "Göz hizası kamera, Enhanced Input, etkileşim.", "Eye-level camera, Enhanced Input, interaction."),
        new("investigation", "Araştırma / Hikâye Başlangıç", "Investigation / Story Starter", CameraMode.ThirdPerson,
            ["interaction", "inventory", "quest", "dialogue", "npc"], "test-arena", SupportLevel.Implemented,
            "Konuşulabilen NPC, ipucu toplama (envanter), görev ve diyalog/altyazı.", "Talkable NPCs, clue pickups (inventory), quests and dialogue/subtitles."),
        new("open-world", "Açık Dünya Başlangıç", "Open World Starter", CameraMode.ThirdPerson, ["interaction", "inventory", "quest", "npc"], "open-world", SupportLevel.Implemented,
            "Motorun OpenWorld harita şablonuyla World Partition haritası. İçerik (şehir, arazi) üretilmez.",
            "World Partition map from the engine's OpenWorld template. No content (city, terrain) is generated."),
        new("vehicle", "Araç Başlangıç (deneysel)", "Vehicle Starter (experimental)", CameraMode.ThirdPerson, ["vehicle"], "vehicle-track", SupportLevel.Experimental,
            "Araç modeli sizden gelmeli; aksi halde yaya karakter kullanılır.", "You must provide the vehicle mesh; otherwise the on-foot character is used."),
    };

    public static readonly IReadOnlyList<GenreInfo> Genres = new List<GenreInfo>
    {
        new("open-world", "Açık dünya", "Open world", "open-world", ["health"], "", ""),
        new("detective", "Polisiye ve dedektiflik", "Crime and detective", "investigation", [], "", ""),
        new("espionage", "İstihbarat ve casusluk temalı kurgu", "Espionage fiction", "investigation", [], "", ""),
        new("tps-action", "Üçüncü şahıs aksiyon", "Third person action", "third-person", ["health", "npc"], "Silah ve dövüş sistemi üretilmez.", "No weapon/combat system is generated."),
        new("fps-action", "Birinci şahıs aksiyon", "First person action", "first-person", ["health", "npc"], "Silah sistemi üretilmez.", "No weapon system is generated."),
        new("battle-royale", "Battle Royale", "Battle Royale", "third-person", ["health", "inventory", "multiplayer"],
            "Daralan alan, eşleştirme ve sunucu altyapısı üretilmez; yalnızca replikasyon iskeleti.", "No shrinking zone, matchmaking or servers; replication skeleton only."),
        new("horror", "Korku ve gerilim", "Horror and thriller", "first-person", ["inventory", "health"], "", ""),
        new("survival", "Hayatta kalma", "Survival", "third-person", ["inventory", "health"], "Açlık/üretim sistemi üretilmez.", "No hunger/crafting system."),
        new("racing", "Yarış", "Racing", "vehicle", [], "Deneysel; araç modeli gerekir.", "Experimental; requires a vehicle mesh."),
        new("vehicle-sim", "Araç simülasyonu", "Vehicle simulation", "vehicle", [], "Deneysel; araç modeli gerekir.", "Experimental; requires a vehicle mesh."),
        new("city-sim", "Şehir simülasyonu", "City simulation", "third-person", [], "Şehir kurma mekaniği üretilmez; gereksinim olarak yazılır.", "No city-building mechanics; written as a requirement."),
        new("story", "Hikâye tabanlı macera", "Story adventure", "investigation", [], "", ""),
        new("rpg", "Rol yapma", "Role playing", "third-person", ["inventory", "quest", "dialogue", "health", "npc"], "Seviye/yetenek ağacı üretilmez.", "No levelling/skill tree."),
        new("sports", "Spor", "Sports", "third-person", [], "Spor kuralları üretilmez.", "No sport rules are generated."),
        new("strategy", "Strateji", "Strategy", "third-person", [], "RTS kamera/birim seçimi üretilmez.", "No RTS camera/unit selection."),
        new("custom", "Tamamen özel oyun", "Fully custom", "third-person", [], "", ""),
    };

    public static readonly IReadOnlyList<MapLayoutInfo> MapLayouts = new List<MapLayoutInfo>
    {
        new("empty", "Boş harita", "Empty map", SupportLevel.Implemented, false, "Işık, gökyüzü ve oyuncu başlangıcı.", "Lights, sky and player start."),
        new("test-arena", "Üçüncü şahıs test alanı", "Third person test arena", SupportLevel.Implemented, false, "Zemin, engeller, NavMesh, örnek NPC/eşya.", "Floor, obstacles, NavMesh, sample NPC/items."),
        new("city-blockout", "Şehir başlangıç sahnesi (gri kutu)", "City starter (grey-box)", SupportLevel.Implemented, false,
            "Bina blokları küplerden oluşan bir yerleşim taslağıdır; gerçek şehir modeli değildir.", "Building blocks are cube placeholders, not a real city model."),
        new("interior", "İç mekân", "Interior", SupportLevel.Implemented, false, "Duvarlarla kapalı oda taslağı.", "Walled room blockout."),
        new("vehicle-track", "Araç test alanı", "Vehicle test area", SupportLevel.Implemented, false, "Geniş düz zemin ve rampalar.", "Large flat ground and ramps."),
        new("quest-test", "Görev test alanı", "Quest test area", SupportLevel.Implemented, false, "Test alanı + görev eşyaları.", "Test arena + quest items."),
        new("open-world", "Açık dünya başlangıç haritası", "Open world starter map", SupportLevel.Implemented, true,
            "Motorun /Engine/Maps/Templates/OpenWorld şablonundan World Partition haritası.", "World Partition map from /Engine/Maps/Templates/OpenWorld."),
        new("countryside", "Kırsal alan", "Countryside", SupportLevel.NotImplemented, false, "Landscape ve bitki örtüsü varlıkları gerekir; bu sürümde yok.", "Needs landscape and foliage assets; not in this version."),
        new("forest", "Orman", "Forest", SupportLevel.NotImplemented, false, "Ağaç/bitki varlıkları gerekir; bu sürümde yok.", "Needs tree/foliage assets; not in this version."),
    };

    public static TemplateInfo? FindTemplate(string id) => Templates.FirstOrDefault(t => t.Id == id);
    public static GenreInfo? FindGenre(string id) => Genres.FirstOrDefault(g => g.Id == id);
    public static MapLayoutInfo? FindMap(string id) => MapLayouts.FirstOrDefault(m => m.Id == id);
}
