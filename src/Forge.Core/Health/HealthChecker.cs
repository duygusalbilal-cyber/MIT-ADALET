using System.Text.Json;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Projects;
using Forge.Core.Unreal;

namespace Forge.Core.Health;

public sealed record HealthItem(string Area, CheckState State, string Message, string? Suggestion = null, string? LogFile = null, int? LogLine = null)
{
    public string Category { get; init; } = "";
    /// <summary>Doluysa Forge bu sorunu düzeltebilir (HealthFixes.Apply).</summary>
    public string? FixId { get; init; }
    /// <summary>true: düzeltme projede anlamlı bir değişiklik yapar; kullanıcı onayı şarttır.</summary>
    public bool FixRisky { get; init; }
    public string Severity => State switch { CheckState.Error => Loc.T("Yüksek", "High"), CheckState.Warning => Loc.T("Orta", "Medium"), CheckState.NotChecked => Loc.T("Bilinmiyor", "Unknown"), _ => Loc.T("Yok", "None") };
    public string FixText => FixId is null ? Loc.T("Elle", "Manual") : FixRisky ? Loc.T("Onayla düzeltilebilir", "Fixable with confirmation") : Loc.T("Güvenli otomatik", "Safe automatic");
}

/// <summary>
/// Proje sağlık merkezi. Dosya düzeyindeki kontroller anında yapılır; Unreal Editor gerektiren kontroller
/// (referanslar, Blueprint derlemesi, harita yükleme) yalnızca Editor doğrulaması çalıştırıldıysa sonuç gösterir,
/// aksi halde "Kontrol edilmedi" kalır — asla "Hazır" gösterilmez.
/// </summary>
public static class HealthChecker
{
    public static List<HealthItem> RunStatic(string projectDir, IReadOnlyList<EngineInstallation> engines)
    {
        var r = new List<HealthItem>();
        var uprojects = Directory.Exists(projectDir) ? Directory.GetFiles(projectDir, "*.uproject") : [];
        if (uprojects.Length != 1)
        {
            r.Add(new(".uproject", CheckState.Error, uprojects.Length == 0 ? Loc.T("Proje dosyası yok.", "No project file.") : Loc.T("Birden fazla .uproject var.", "Multiple .uproject files.")));
            return r;
        }
        var up = uprojects[0];
        var name = Path.GetFileNameWithoutExtension(up);
        JsonDocument? doc = null;
        try { doc = JsonDocument.Parse(File.ReadAllText(up), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); r.Add(new(".uproject", CheckState.Ready, Loc.T("Geçerli JSON.", "Valid JSON."))); }
        catch (JsonException ex) { r.Add(new(".uproject", CheckState.Error, Loc.T("Geçersiz JSON: ", "Invalid JSON: ") + ex.Message)); return r; }

        using (doc)
        {
            var root = doc.RootElement;
            var assoc = root.TryGetProperty("EngineAssociation", out var a) ? a.GetString() ?? "" : "";
            var engine = EngineDiscovery.Match(engines, assoc);
            var candidate = engines.FirstOrDefault(e => e.IsSupported && e.HasEditor) ?? engines.FirstOrDefault(e => e.IsSupported);
            if (engine is null) r.Add(new(Loc.T("Motor sürümü", "Engine version"), CheckState.Error, Loc.T($"EngineAssociation '{assoc}' bu bilgisayarda kurulu değil.", $"Engine '{assoc}' is not installed."),
                candidate is null ? Loc.T("Unreal Engine kurun veya Unreal Engine sayfasından klasörünü ekleyin.", "Install Unreal Engine.") : Loc.T($"Projeyi kurulu UE {candidate.Version} sürümüne bağla (.uproject yedeklenir).", $"Bind project to installed UE {candidate.Version}."))
                { Category = Loc.T("Motor", "Engine"), FixId = candidate is null ? null : "set-engine:" + candidate.Association, FixRisky = true });
            else r.Add(new(Loc.T("Motor sürümü", "Engine version"), CheckState.Ready, engine.Display));

            if (root.TryGetProperty("Modules", out var mods))
                foreach (var m in mods.EnumerateArray())
                {
                    var mn = m.GetProperty("Name").GetString()!;
                    var src = Path.Combine(projectDir, "Source", mn);
                    bool buildCs = File.Exists(Path.Combine(src, mn + ".Build.cs"));
                    r.Add(new(Loc.T("C++ modülü ", "C++ module ") + mn, buildCs ? CheckState.Ready : CheckState.Error,
                        buildCs ? src : Loc.T($"{mn}.Build.cs eksik.", $"{mn}.Build.cs missing.")));
                }
            foreach (var t in new[] { $"{name}.Target.cs", $"{name}Editor.Target.cs" })
                if (Directory.Exists(Path.Combine(projectDir, "Source")))
                    r.Add(new("Target.cs", File.Exists(Path.Combine(projectDir, "Source", t)) ? CheckState.Ready : CheckState.Error, t));

            bool pythonEnabled = root.TryGetProperty("Plugins", out var pl0) && pl0.EnumerateArray().Any(p => p.TryGetProperty("Name", out var n) && n.GetString() == "PythonScriptPlugin" && (!p.TryGetProperty("Enabled", out var en0) || en0.ValueKind != JsonValueKind.False));
            if (!pythonEnabled)
                r.Add(new("Plugin PythonScriptPlugin", CheckState.Warning, Loc.T("Editor otomasyonu (içe aktarma, harita, doğrulama) için gerekli Python eklentisi projede etkin değil.", "Python plugin needed for editor automation is not enabled."),
                    Loc.T(".uproject'e PythonScriptPlugin ve EditorScriptingUtilities (yalnızca Editor) eklenir.", "Adds PythonScriptPlugin to .uproject.")) { Category = "Plugin", FixId = "enable-python" });
            if (root.TryGetProperty("Plugins", out var plugins))
            {
                var projectPlugins = Directory.Exists(Path.Combine(projectDir, "Plugins"))
                    ? Directory.EnumerateFiles(Path.Combine(projectDir, "Plugins"), "*.uplugin", SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string?>();
                var enginePlugins = engine is null ? null : EnginePluginIndex.Get(engine);
                foreach (var p in plugins.EnumerateArray())
                {
                    var pn = p.GetProperty("Name").GetString()!;
                    if (p.TryGetProperty("Enabled", out var en) && en.ValueKind == JsonValueKind.False) continue;
                    if (projectPlugins.Contains(pn)) r.Add(new("Plugin " + pn, CheckState.Ready, Loc.T("Proje içinde", "In project")));
                    else if (enginePlugins is null) r.Add(new("Plugin " + pn, CheckState.NotChecked, Loc.T("Motor bulunmadığı için kontrol edilmedi.", "Not checked: engine missing.")));
                    else if (enginePlugins.Contains(pn)) r.Add(new("Plugin " + pn, CheckState.Ready, Loc.T("Motorda mevcut", "Available in engine")));
                    else r.Add(new("Plugin " + pn, CheckState.Error, Loc.T("Plugin bulunamadı.", "Plugin not found."), Loc.T("Plugins klasörüne ekleyin veya .uproject'ten kaldırın.", "Add it to Plugins or remove from .uproject.")));
                }
            }
        }

        // Varsayılan harita
        var ini = Path.Combine(projectDir, "Config", "DefaultEngine.ini");
        var defaultMap = File.Exists(ini) ? File.ReadLines(ini).FirstOrDefault(l => l.StartsWith("GameDefaultMap=", StringComparison.OrdinalIgnoreCase))?.Split('=', 2)[1] : null;
        if (defaultMap is null) r.Add(new(Loc.T("Varsayılan harita", "Default map"), CheckState.Warning, Loc.T("GameDefaultMap tanımlı değil.", "GameDefaultMap not set.")));
        else
        {
            var pkg = defaultMap.Split('.')[0];
            var file = pkg.StartsWith("/Game/") ? Path.Combine(projectDir, "Content", pkg[6..].Replace('/', Path.DirectorySeparatorChar) + ".umap") : null;
            var exists = file is not null && File.Exists(file);
            var other = exists ? null : FirstMap(projectDir);
            r.Add(new(Loc.T("Varsayılan harita", "Default map"), exists ? CheckState.Ready : CheckState.Error,
                exists ? pkg : Loc.T($"{pkg} haritası yok. Paketleme yapılamaz.", $"{pkg} map missing. Cannot package."),
                other is null ? Loc.T("Haritalar bölümünden harita oluşturun.", "Create a map in the Maps page.") : Loc.T($"Projede var olan {other} haritasını varsayılan yap.", $"Use existing map {other}."))
                { Category = Loc.T("Harita", "Map"), FixId = other is null ? null : "set-default-map:" + other });
        }

        // Disk ve izinler
        try
        {
            var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(projectDir))!).AvailableFreeSpace;
            r.Add(new(Loc.T("Disk alanı", "Disk space"), free < 20L << 30 ? CheckState.Error : free < 50L << 30 ? CheckState.Warning : CheckState.Ready, $"{free >> 30} GB"));
        }
        catch (Exception ex) { r.Add(new(Loc.T("Disk alanı", "Disk space"), CheckState.NotChecked, ex.Message)); }
        try
        {
            var probe = Path.Combine(projectDir, "Saved", ".forge-write-test");
            Directory.CreateDirectory(Path.GetDirectoryName(probe)!);
            File.WriteAllText(probe, "ok"); File.Delete(probe);
            r.Add(new(Loc.T("Yazma izni", "Write permission"), CheckState.Ready, projectDir));
        }
        catch (Exception ex) { r.Add(new(Loc.T("Yazma izni", "Write permission"), CheckState.Error, ex.Message)); }

        r.Add(new(Loc.T("Mimari", "Architecture"), Environment.Is64BitOperatingSystem ? CheckState.Ready : CheckState.Error, Environment.Is64BitOperatingSystem ? "x64" : Loc.T("32-bit Windows desteklenmez.", "32-bit Windows is not supported.")));

        // Son durumlar (forge.project.json)
        var st = ForgeProjectState.Load(projectDir);
        r.Add(new(Loc.T("C++ derlemesi", "C++ build"), Map(st?.CppBuild), st?.LastBuildUtc is { } lb ? lb.ToLocalTime().ToString("g") : Loc.T("Henüz derlenmedi", "Not built yet")));
        r.Add(new(Loc.T("Editor referans/Blueprint/harita doğrulaması", "Editor reference/Blueprint/map validation"), Map(st?.EditorValidation),
            st?.EditorValidation is null or StepStatus.NotChecked ? Loc.T("Editor doğrulaması çalıştırılmadı.", "Editor validation not run.") : Loc.T("Son Editor doğrulaması", "Last editor validation")));
        r.Add(new(Loc.T("Paketleme", "Packaging"), Map(st?.Package), st?.LastPackageDir ?? Loc.T("Henüz paketlenmedi", "Not packaged yet")));

        // Son Unreal logundaki hatalar
        var logDir = Path.Combine(projectDir, "Saved", "Logs");
        var lastLog = Directory.Exists(logDir) ? new DirectoryInfo(logDir).GetFiles("*.log").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault() : null;
        if (lastLog is not null)
        {
            var issues = LogAnalyzer.Analyze(ReadShared(lastLog.FullName)).Where(i => i.Severity == "Hata").Take(10).ToList();
            if (issues.Count == 0) r.Add(new(Loc.T("Son Unreal logu", "Last Unreal log"), CheckState.Ready, lastLog.Name, null, lastLog.FullName));
            foreach (var i in issues) r.Add(new(Loc.T("Log: ", "Log: ") + lastLog.Name, CheckState.Error, i.Explanation + "\n" + i.Line, i.Suggestion, lastLog.FullName, i.LineNumber));
        }
        return r;
    }

    private static string? FirstMap(string projectDir)
    {
        var content = Path.Combine(projectDir, "Content");
        if (!Directory.Exists(content)) return null;
        var f = Directory.EnumerateFiles(content, "*.umap", SearchOption.AllDirectories).OrderBy(x => x.Length).FirstOrDefault();
        return f is null ? null : "/Game/" + Path.GetRelativePath(content, f).Replace('\\', '/')[..^5];
    }

    private static IEnumerable<string> ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sr = new StreamReader(fs);
        string? l;
        var lines = new List<string>();
        while ((l = sr.ReadLine()) is not null) lines.Add(l);
        return lines;
    }

    public static CheckState Map(StepStatus? s) => s switch
    {
        StepStatus.Ready => CheckState.Ready,
        StepStatus.Warning => CheckState.Warning,
        StepStatus.Error => CheckState.Error,
        _ => CheckState.NotChecked,
    };
}

/// <summary>Motor plugin'lerinin adlarını bir kez tarayıp önbelleğe alır.</summary>
public static class EnginePluginIndex
{
    private static readonly Dictionary<string, HashSet<string>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static HashSet<string> Get(EngineInstallation e)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(e.RootDir, out var s)) return s;
            s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dir = Path.Combine(e.EngineDir, "Plugins");
            if (Directory.Exists(dir))
                foreach (var f in Directory.EnumerateFiles(dir, "*.uplugin", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
                    s.Add(Path.GetFileNameWithoutExtension(f));
            Cache[e.RootDir] = s;
            return s;
        }
    }
}

/// <summary>Sağlık merkezindeki düzeltilebilir sorunları uygular. Değiştirilen her dosya önce Saved/Forge/FixBackups altına yedeklenir.</summary>
public static class HealthFixes
{
    public static string Apply(string projectDir, string fixId)
    {
        var up = Directory.GetFiles(projectDir, "*.uproject").Single();
        string Backup(string file)
        {
            var dir = Path.Combine(projectDir, "Saved", "Forge", "FixBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(dir);
            var dest = Path.Combine(dir, Path.GetFileName(file));
            File.Copy(file, dest, true);
            return dest;
        }
        if (fixId.StartsWith("set-default-map:"))
        {
            var pkg = fixId["set-default-map:".Length..];
            var ini = Path.Combine(projectDir, "Config", "DefaultEngine.ini");
            if (File.Exists(ini)) Backup(ini);
            var game = Path.Combine(projectDir, "Config", "DefaultGame.ini");
            if (File.Exists(game)) Backup(game);
            ForgeWorkflow.SetDefaultMap(projectDir, pkg);
            return Loc.T($"Varsayılan harita {pkg} yapıldı (ini dosyaları yedeklendi).", $"Default map set to {pkg}.");
        }
        if (fixId == "enable-python" || fixId.StartsWith("set-engine:"))
        {
            var b = Backup(up);
            var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(up))!.AsObject();
            if (fixId == "enable-python")
            {
                if (root["Plugins"] is not System.Text.Json.Nodes.JsonArray) root["Plugins"] = new System.Text.Json.Nodes.JsonArray();
                var plugins = (System.Text.Json.Nodes.JsonArray)root["Plugins"]!;
                foreach (var name in new[] { "PythonScriptPlugin", "EditorScriptingUtilities" })
                {
                    var existing = plugins.FirstOrDefault(p => (string?)p?["Name"] == name);
                    if (existing is not null) existing["Enabled"] = true;
                    else plugins.Add(new System.Text.Json.Nodes.JsonObject { ["Name"] = name, ["Enabled"] = true, ["TargetAllowList"] = new System.Text.Json.Nodes.JsonArray("Editor") });
                }
            }
            else root["EngineAssociation"] = fixId["set-engine:".Length..];
            AtomicFile.WriteAllText(up, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return Loc.T($"{Path.GetFileName(up)} güncellendi. Yedek: {b}", $"{Path.GetFileName(up)} updated. Backup: {b}");
        }
        throw new NotSupportedException(fixId);
    }
}
