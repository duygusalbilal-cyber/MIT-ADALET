namespace Forge.Core.Domain;

/// <summary>Bir profil hedefini (mekanik/ortam) bir modüle bağlar; modülü olmayan hedefler gereksinim olarak kalır.</summary>
public sealed record ProfileTarget(string NameTr, string NameEn, string? ModuleId, string? ScanPattern)
{
    public string Name => Loc.T(NameTr, NameEn);
}

public sealed record GameProfile(string Id, string TitleTr, string TitleEn, string SubtitleTr, string DefaultProjectDir, GameManifest Manifest,
    IReadOnlyList<ProfileTarget> Mechanics, IReadOnlyList<string> Environments)
{
    public string Title => Loc.T(TitleTr, TitleEn);
}

/// <summary>Hazır oyun profilleri. İlk kurulumda varsayılan profil MİT — GÖLGE HATTI'dır.</summary>
public static class GameProfiles
{
    public const string MitId = "mit-golge-hatti";

    public static readonly IReadOnlyList<ProfileTarget> MitMechanics = new List<ProfileTarget>
    {
        new("Üçüncü şahıs hareket", "Third person movement", ModuleCatalog.Core, @"\bAddMovementInput\b"),
        new("Sinematik kamera", "Cinematic camera", null, @"\bULevelSequence|CineCameraActor|ACineCameraActor"),
        new("Karakter animasyonları", "Character animations", null, @"\bUAnimInstance\b|AnimBlueprint"),
        new("Türkçe diyalog", "Turkish dialogue", "dialogue", @"\bFForgeDialogueLine\b|Dialogue"),
        new("Çok dilli diyalog altyapısı", "Multilingual dialogue", "dialogue", @"NSLOCTEXT|LOCTEXT"),
        new("Görev sistemi", "Quest system", "quest", @"\bUForgeQuestSubsystem\b|Quest"),
        new("Delil sistemi", "Evidence system", "evidence", @"\bUForgeEvidenceSubsystem\b|Evidence|Delil"),
        new("Etkileşim sistemi", "Interaction system", "interaction", @"\bIForgeInteractable\b|Interact"),
        new("Telefon sistemi", "Phone system", "phone", @"\bUForgePhoneComponent\b|Phone"),
        new("NPC sistemi", "NPC system", "npc", @"\bAAIController\b"),
        new("Araç sistemi", "Vehicle system", "vehicle", @"\bAWheeledVehiclePawn\b"),
        new("Harita sistemi (mini harita)", "Map system (minimap)", null, @"Minimap|MiniMap"),
        new("Kayıt/yükleme sistemi", "Save/load system", ModuleCatalog.Core, @"\bUSaveGame\b"),
        new("Türkçe arayüz", "Turkish UI", ModuleCatalog.Core, @"NSLOCTEXT|LOCTEXT"),
        new("Grafik ayarları", "Graphics settings", null, @"UGameUserSettings.*SetOverallScalabilityLevel|SetOverallScalabilityLevel"),
        new("Ses ayarları", "Audio settings", null, @"USoundMix|SoundClass"),
    };

    public static GameManifest MitManifest() => new()
    {
        ProfileId = MitId,
        DisplayName = "MİT — Gölge Hattı",
        ProjectName = "MIT",
        Episode = "İstanbul — İlk İz",
        DefaultMapName = "IlkIz",
        GenreId = "espionage",
        TemplateId = "investigation",
        Description = "Üçüncü şahıs polisiye ve istihbarat macerası. Hikâye, karakterler ve kuruluşlar kurgusaldır.",
        Country = "Türkiye",
        Region = "İstanbul",
        EpisodeBased = true,
        Camera = CameraMode.ThirdPerson,
        Players = PlayerMode.SinglePlayer,
        GameLanguage = "tr",
        VoiceLanguage = "tr",
        SubtitleLanguages = ["tr", "en"],
        Graphics = GraphicsTarget.High,
        EngineVersion = "5.9.0",
        MainCharacterType = "İnsan (oyuncu: Mert Karahan)",
        CharacterCount = 6,
        Characters = ["Mert Karahan", "Elif Arslan", "Baran Yılmaz", "Selin Demir", "Kemal Ersoy", "Deniz Acar"],
        Modules = ["interaction", "inventory", "quest", "dialogue", "npc", "evidence", "phone", "vehicle"],
        Mechanics = MitMechanics.Select(m => m.NameTr).ToList(),
        Environments = ["İstanbul sokakları", "Türk restoranları", "Çay ocakları", "Apartmanlar", "Ofisler", "Araçlar", "Sokak mobilyaları", "Türkçe tabelalar", "Yaşayan şehir çevresi"],
        MapLayout = "city-blockout",
        Requirements =
        [
            "Sinematik kamera ve Sequencer sahneleri: hazır modül yok",
            "Karakter animasyonları: kullanıcının Skeletal Mesh ve animasyonları gerekir",
            "Mini harita, grafik ayarları ve ses ayarları menüleri: bu sürümde modül yok",
            "İstanbul çevresi (sokaklar, restoranlar, çay ocakları, apartmanlar, tabelalar): gerçek 3D varlıklar gerekir; yalnızca gri kutu taslak üretilebilir",
            "Yaşayan şehir (kalabalık, trafik): üretilmez",
        ],
    };

    public static readonly IReadOnlyList<GameProfile> All = new List<GameProfile>
    {
        new(MitId, "MİT — GÖLGE HATTI", "MİT — SHADOW LINE", "İstanbul — İlk İz · UE 5.9.0 · Win64",
            OperatingSystem.IsWindows() ? @"C:\Projects\MIT-GAME" : Path.Combine(Path.GetTempPath(), "Projects", "MIT-GAME"),
            MitManifest(), MitMechanics, MitManifest().Environments),
    };

    public static GameProfile? Find(string id) => All.FirstOrDefault(p => p.Id == id);
}
