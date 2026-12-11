using System.Globalization;
using Forge.Core.Domain;

namespace Forge.Core.Text;

public sealed record IdeaFinding(string Keyword, string? ModuleId, string? Setting, string MessageTr, string MessageEn, bool Supported)
{
    public string Message => Loc.T(MessageTr, MessageEn);
}

public sealed class IdeaAnalysis
{
    public List<IdeaFinding> Findings { get; } = new();
    public HashSet<string> SuggestedModules { get; } = new();
    public CameraMode? Camera { get; set; }
    public bool? OpenWorld { get; set; }
    public bool? Multiplayer { get; set; }
    public string? GenreId { get; set; }
    public List<string> Requirements { get; } = new();
}

/// <summary>
/// "Nasıl bir oyun yapmak istiyorsun?" metnini kurallı anahtar kelime eşleştirmesiyle işler.
/// Bu bir yapay zekâ değildir: yalnızca tanımlı kelimeleri tanır, tanıyamadıklarını gereksinim olarak listeler.
/// </summary>
public static class IdeaAnalyzer
{
    private sealed record Rule(string[] Keys, Action<IdeaAnalysis, string> Apply);

    private static IdeaFinding Mod(string kw, string id, string tr, string en) => new(kw, id, null, tr, en, true);
    private static IdeaFinding Req(string kw, string tr, string en) => new(kw, null, null, tr, en, false);

    private static readonly List<Rule> Rules = new()
    {
        new(["üçüncü şahıs", "3. şahıs", "third person", "third-person", "tps"], (a, k) => { a.Camera = CameraMode.ThirdPerson; a.Findings.Add(new(k, null, "camera", "Kamera: üçüncü şahıs", "Camera: third person", true)); }),
        new(["birinci şahıs", "1. şahıs", "first person", "first-person", "fps"], (a, k) => { a.Camera = CameraMode.FirstPerson; a.Findings.Add(new(k, null, "camera", "Kamera: birinci şahıs", "Camera: first person", true)); }),
        new(["açık dünya", "open world", "open-world"], (a, k) => { a.OpenWorld = true; a.Findings.Add(new(k, null, "openWorld", "Açık dünya: World Partition haritası", "Open world: World Partition map", true)); }),
        new(["çok oyunculu", "multiplayer", "online", "co-op", "coop"], (a, k) => { a.Multiplayer = true; a.SuggestedModules.Add("multiplayer"); a.Findings.Add(new(k, "multiplayer", null, "Çok oyunculu: yalnızca replikasyon iskeleti (deneysel)", "Multiplayer: replication skeleton only (experimental)", true)); }),
        new(["envanter", "eşya", "inventory", "item"], (a, k) => { a.SuggestedModules.Add("inventory"); a.Findings.Add(Mod(k, "inventory", "Envanter modülü eklenecek", "Inventory module will be added")); }),
        new(["görev", "quest", "mission"], (a, k) => { a.SuggestedModules.Add("quest"); a.Findings.Add(Mod(k, "quest", "Görev modülü eklenecek", "Quest module will be added")); }),
        new(["diyalog", "konuşma", "dialogue", "dialog", "altyazı", "subtitle"], (a, k) => { a.SuggestedModules.Add("dialogue"); a.Findings.Add(Mod(k, "dialogue", "Diyalog/altyazı modülü eklenecek", "Dialogue/subtitle module will be added")); }),
        new(["npc", "yaya", "vatandaş", "pedestrian"], (a, k) => { a.SuggestedModules.Add("npc"); a.Findings.Add(Mod(k, "npc", "Basit NPC modülü eklenecek (dolaşma). Kalabalık simülasyonu üretilmez.", "Simple NPC module will be added (wandering). No crowd simulation.")); }),
        new(["etkileşim", "interaction", "kapı", "door"], (a, k) => { a.SuggestedModules.Add("interaction"); a.Findings.Add(Mod(k, "interaction", "Etkileşim modülü eklenecek", "Interaction module will be added")); }),
        new(["sağlık", "hasar", "can ", "health", "damage"], (a, k) => { a.SuggestedModules.Add("health"); a.Findings.Add(Mod(k, "health", "Sağlık/hasar modülü eklenecek", "Health/damage module will be added")); }),
        new(["araç", "araba", "otomobil", "vehicle", "car"], (a, k) => { a.SuggestedModules.Add("vehicle"); a.Findings.Add(new(k, "vehicle", null, "Araç modülü (deneysel): sürülebilir olması için kendi araç modelinizi aktarmalısınız.", "Vehicle module (experimental): you must import your own vehicle mesh to drive it.", true)); }),
        new(["polisiye", "dedektif", "detective", "crime", "soruşturma"], (a, k) => { a.GenreId ??= "detective"; a.Findings.Add(new(k, null, "genre", "Tür önerisi: polisiye/dedektiflik", "Genre suggestion: detective", true)); }),
        new(["korku", "horror", "gerilim"], (a, k) => { a.GenreId ??= "horror"; a.Findings.Add(new(k, null, "genre", "Tür önerisi: korku", "Genre suggestion: horror", true)); }),
        new(["yarış", "racing"], (a, k) => { a.GenreId ??= "racing"; a.Findings.Add(new(k, null, "genre", "Tür önerisi: yarış (deneysel)", "Genre suggestion: racing (experimental)", true)); }),
        new(["battle royale"], (a, k) => { a.GenreId ??= "battle-royale"; a.Findings.Add(new(k, null, "genre", "Tür önerisi: Battle Royale (iskelet)", "Genre suggestion: Battle Royale (skeleton)", true)); }),
        // Desteklenmeyen ama tanınan istekler → gereksinim
        new(["gerçekçi şehir", "realistic city", "istanbul", "ankara", "izmir", "şehir atmosferi"], (a, k) => a.Findings.Add(Req(k, "Gerçek şehir modeli otomatik üretilmez; şehir varlıklarını kendiniz aktarmalısınız. Gri kutu şehir taslağı oluşturulabilir.", "A real city model is not generated; import your own city assets. A grey-box city layout can be created."))),
        new(["restoran", "restaurant", "dükkan", "market", "shop"], (a, k) => a.Findings.Add(Req(k, "Restoran/dükkan mekaniği hazır modül değil; gereksinim olarak plana yazıldı.", "Restaurant/shop mechanics are not a ready module; written to the plan as a requirement."))),
        new(["silah", "ateş", "weapon", "gun", "shoot"], (a, k) => a.Findings.Add(Req(k, "Silah sistemi bu sürümde yok; gereksinim olarak plana yazıldı.", "Weapon system is not in this version; written as a requirement."))),
        new(["seslendirme", "voice acting", "dublaj"], (a, k) => a.Findings.Add(Req(k, "Seslendirme üretilmez; ses dosyalarınızı Dosya Aktarma ile ekleyin.", "Voice-over is not generated; import your audio files."))),
        new(["türkçe konuşan", "konuşan karakter", "talking character"], (a, k) => { a.SuggestedModules.Add("dialogue"); a.Findings.Add(Req(k, "Konuşma metinleri diyalog tablosuna yazılabilir; ses/dudak senkronu üretilmez.", "Lines can go in the dialogue table; no audio/lip-sync is generated.")); }),
        new(["mini harita", "minimap", "harita ekranı"], (a, k) => a.Findings.Add(Req(k, "Mini harita bu sürümde yok.", "Minimap is not in this version."))),
        new(["ana menü", "main menu"], (a, k) => a.Findings.Add(Req(k, "Ana menü bu sürümde yok.", "Main menu is not in this version."))),
    };

    public static IdeaAnalysis Analyze(string text)
    {
        var a = new IdeaAnalysis();
        if (string.IsNullOrWhiteSpace(text)) return a;
        var lower = " " + text.ToLower(new CultureInfo("tr-TR")) + " ";
        var lowerInv = " " + text.ToLowerInvariant() + " ";
        foreach (var rule in Rules)
        {
            var hit = rule.Keys.FirstOrDefault(k => ContainsWord(lower, k) || ContainsWord(lowerInv, k));
            if (hit is not null) rule.Apply(a, hit);
        }
        foreach (var f in a.Findings.Where(f => !f.Supported))
            a.Requirements.Add($"[{f.Keyword}] {f.MessageTr}");
        return a;
    }

    private static bool ContainsWord(string haystack, string key)
    {
        int i = 0;
        while ((i = haystack.IndexOf(key, i, StringComparison.Ordinal)) >= 0)
        {
            bool startOk = i == 0 || !char.IsLetterOrDigit(haystack[i - 1]);
            // Türkçe ekleri kabul et ("görevler", "araçlar") → kelime sonu kontrolü yok; ama baş sınırı şart.
            if (startOk) return true;
            i += key.Length;
        }
        return false;
    }
}
