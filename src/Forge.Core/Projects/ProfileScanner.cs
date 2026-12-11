using System.Text.Json;
using System.Text.RegularExpressions;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Unreal;

namespace Forge.Core.Projects;

/// <summary>Kurulu / Eksik / Uyumsuz / Test edilmedi / Hatalı</summary>
public enum FeatureStatus { Installed, Missing, Incompatible, NotTested, Broken }

public sealed record FeatureScan(string Area, FeatureStatus Status, string Detail)
{
    public string StatusText => Status switch
    {
        FeatureStatus.Installed => Loc.T("Kurulu", "Installed"),
        FeatureStatus.Missing => Loc.T("Eksik", "Missing"),
        FeatureStatus.Incompatible => Loc.T("Uyumsuz", "Incompatible"),
        FeatureStatus.NotTested => Loc.T("Test edilmedi", "Not tested"),
        _ => Loc.T("Hatalı", "Broken"),
    };
}

/// <summary>
/// Mevcut bir Unreal projesini bir oyun profiline göre tarar. Bir sistemi yalnızca kaynakta bulduğu için "Kurulu" saymaz:
/// kod bulunduysa ve C++ derlemesi başarılıysa "Kurulu (derlendi)", derlenmediyse "Test edilmedi", derleme hatalıysa "Hatalı".
/// </summary>
public static class ProfileScanner
{
    public const string PrototypeRepo = "https://github.com/duygusalbilal-cyber/MIT-ADALET.git";
    /// <summary>Eski MİT · İlk İz prototipinin dosyalarının bulunduğu son commit (sonraki commit depoyu temizledi).</summary>
    public const string PrototypeCommit = "fa53dc2b3a43c1aa2da0a020a315679c7bee8c44";

    public static List<FeatureScan> Scan(string projectDir, GameProfile profile, IReadOnlyList<EngineInstallation> engines)
    {
        var r = new List<FeatureScan>();
        var m = profile.Manifest;
        if (!Directory.Exists(projectDir))
        {
            r.Add(new(Loc.T("Proje klasörü", "Project folder"), FeatureStatus.Missing,
                Loc.T($"{projectDir} bulunamadı. Yeni proje oluşturabilir veya (onayınızla) eski prototipi geri yükleyebilirsiniz.", $"{projectDir} not found.")));
            return r;
        }
        r.Add(new(Loc.T("Proje klasörü", "Project folder"), FeatureStatus.Installed, projectDir));

        var ups = Directory.GetFiles(projectDir, "*.uproject");
        if (ups.Length != 1)
        {
            r.Add(new(".uproject", ups.Length == 0 ? FeatureStatus.Missing : FeatureStatus.Broken, ups.Length == 0 ? Loc.T("Proje dosyası yok.", "No project file.") : Loc.T("Birden fazla .uproject var.", "Multiple .uproject files.")));
            return r;
        }
        string assoc = "";
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ups[0]), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            assoc = doc.RootElement.TryGetProperty("EngineAssociation", out var a) ? a.GetString() ?? "" : "";
            r.Add(new(".uproject", FeatureStatus.Installed, Path.GetFileName(ups[0])));
        }
        catch (JsonException ex)
        {
            r.Add(new(".uproject", FeatureStatus.Broken, Loc.T("Geçersiz JSON: ", "Invalid JSON: ") + ex.Message));
            return r;
        }

        // Motor sürümü
        var target = m.EngineVersion.Length >= 3 ? string.Join('.', m.EngineVersion.Split('.').Take(2)) : m.EngineVersion;
        var engine = EngineDiscovery.Match(engines, assoc);
        if (engine is null)
            r.Add(new(Loc.T("Motor sürümü", "Engine version"), FeatureStatus.Missing, Loc.T($"EngineAssociation '{assoc}' kurulu değil (hedef {m.EngineVersion}).", $"Engine '{assoc}' not installed.")));
        else if (target.Length > 0 && engine.Version.Short != target)
            r.Add(new(Loc.T("Motor sürümü", "Engine version"), FeatureStatus.Incompatible, Loc.T($"Proje UE {engine.Version} ile ilişkili, profil hedefi {m.EngineVersion}.", $"Project uses UE {engine.Version}, profile targets {m.EngineVersion}.")));
        else
            r.Add(new(Loc.T("Motor sürümü", "Engine version"), FeatureStatus.Installed, $"UE {engine.Version} — {engine.RootDir}"));

        var state = ForgeProjectState.Load(projectDir);
        var build = state?.CppBuild ?? StepStatus.NotChecked;
        var validation = state?.EditorValidation ?? StepStatus.NotChecked;

        // C++ kaynakları
        var src = Path.Combine(projectDir, "Source");
        var sources = Directory.Exists(src)
            ? Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".h") || f.EndsWith(".cpp")).ToList()
            : new List<string>();
        r.Add(new(Loc.T("C++ kaynak kodları", "C++ sources"), sources.Count == 0 ? FeatureStatus.Missing : CodeStatus(build),
            sources.Count == 0 ? Loc.T("Source klasöründe .h/.cpp yok.", "No .h/.cpp in Source.") : Loc.T($"{sources.Count} dosya · {BuildText(build)}", $"{sources.Count} files · {BuildText(build)}")));
        var allCode = string.Join("\n", sources.Select(f => { try { return File.ReadAllText(f); } catch (IOException) { return ""; } }));

        // Harita
        var mapName = string.IsNullOrWhiteSpace(m.DefaultMapName) ? "Main" : m.DefaultMapName;
        var mapFile = Path.Combine(projectDir, "Content", "Maps", mapName + ".umap");
        if (!File.Exists(mapFile))
            r.Add(new(Loc.T($"{mapName} haritası", $"{mapName} map"), FeatureStatus.Missing, Loc.T($"Content/Maps/{mapName}.umap yok. Haritalar sayfasından oluşturulabilir.", $"Content/Maps/{mapName}.umap missing.")));
        else if (!AssetClassifier.HasUAssetMagic(mapFile))
            r.Add(new(Loc.T($"{mapName} haritası", $"{mapName} map"), FeatureStatus.Broken, Loc.T("Dosya Unreal paket imzası taşımıyor.", "Not a valid Unreal package.")));
        else
            r.Add(new(Loc.T($"{mapName} haritası", $"{mapName} map"), validation switch
            {
                StepStatus.Ready => FeatureStatus.Installed,
                StepStatus.Error => FeatureStatus.Broken,
                _ => FeatureStatus.NotTested,
            }, validation == StepStatus.Ready ? Loc.T("Editor'da yüklendi", "Loaded in editor") : Loc.T("Dosya var; Editor yükleme testi yapılmadı", "File exists; editor load test not run")));

        r.Add(new(Loc.T("Harita bağımlılıkları", "Map dependencies"), validation switch
        {
            StepStatus.Ready => FeatureStatus.Installed,
            StepStatus.Error => FeatureStatus.Broken,
            _ => FeatureStatus.NotTested,
        }, Loc.T("Hata Kontrolü → Editor doğrulaması ile denetlenir", "Checked by Editor validation")));

        // Temel sınıflar
        foreach (var (area, pattern) in new[]
        {
            (Loc.T("Oyun modu", "Game mode"), @":\s*public\s+AGameMode(Base)?\b"),
            ("Player Controller", @":\s*public\s+APlayerController\b"),
            (Loc.T("Ana karakter", "Main character"), @":\s*public\s+ACharacter\b"),
        })
            r.Add(CodeFeature(area, pattern, allCode, build));

        // Profil mekanikleri
        foreach (var mech in profile.Mechanics)
        {
            var scan = mech.ScanPattern is null ? null : CodeFeature(mech.Name, mech.ScanPattern, allCode, build);
            if (scan is not null && scan.Status != FeatureStatus.Missing) { r.Add(scan with { Detail = scan.Detail + (mech.ModuleId is null ? "" : $" · modül: {mech.ModuleId}") }); continue; }
            r.Add(new(mech.Name, FeatureStatus.Missing, mech.ModuleId is null
                ? Loc.T("Kodda bulunamadı. Forge'da hazır modülü yok; gereksinim olarak planda.", "Not found. No ready module in Forge.")
                : Loc.T($"Kodda bulunamadı. Oyun Sistemleri'nden '{mech.ModuleId}' modülü eklenebilir.", $"Not found. Add module '{mech.ModuleId}' from Game Systems.")));
        }

        // Karakter modelleri
        var charDir = Path.Combine(projectDir, "Content", "Characters");
        foreach (var c in m.Characters)
        {
            var folder = AssetClassifier.Sanitize(Text.ProjectNameNormalizer.Normalize(c));
            var hasMesh = Directory.Exists(charDir) && Directory.EnumerateFiles(charDir, "SK_*.uasset", SearchOption.AllDirectories)
                .Any(f => f.Contains(folder, StringComparison.OrdinalIgnoreCase) || f.Contains(c.Split(' ')[0], StringComparison.OrdinalIgnoreCase));
            r.Add(new(Loc.T("Karakter: ", "Character: ") + c, hasMesh ? FeatureStatus.NotTested : FeatureStatus.Missing,
                hasMesh ? Loc.T("Skeletal Mesh dosyası bulundu; Editor'da doğrulanmadı.", "Skeletal Mesh found; not verified.") : Loc.T("Model yok. Dosya Aktar ile Content/Characters/<ad>/ altına ekleyin.", "No model. Import it.")));
        }
        return r;
    }

    private static FeatureScan CodeFeature(string area, string pattern, string code, StepStatus build)
    {
        if (!Regex.IsMatch(code, pattern)) return new(area, FeatureStatus.Missing, Loc.T("Kaynak kodda bulunamadı.", "Not found in source."));
        return new(area, CodeStatus(build), Loc.T("Kodda var · ", "In code · ") + BuildText(build));
    }

    private static FeatureStatus CodeStatus(StepStatus build) => build switch
    {
        StepStatus.Ready => FeatureStatus.Installed,
        StepStatus.Error => FeatureStatus.Broken,
        _ => FeatureStatus.NotTested,
    };

    private static string BuildText(StepStatus build) => build switch
    {
        StepStatus.Ready => Loc.T("C++ derlendi, oyun içi davranış test edilmedi", "C++ built, gameplay not tested"),
        StepStatus.Error => Loc.T("son C++ derlemesi HATALI", "last C++ build FAILED"),
        _ => Loc.T("Forge ile derlenmedi", "not built with Forge"),
    };
}
