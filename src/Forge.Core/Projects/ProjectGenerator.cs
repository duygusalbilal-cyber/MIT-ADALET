using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Templates;
using Forge.Core.Text;

namespace Forge.Core.Projects;

public sealed class FolderConflictException(string path) : IOException(Loc.T($"Hedef klasör zaten var: {path}", $"Target folder already exists: {path}"))
{
    public string Path { get; } = path;
}

public sealed class GenerationResult
{
    public required string ProjectDir { get; init; }
    public required string UProjectPath { get; init; }
    public required string ProjectName { get; init; }
    public required List<string> Modules { get; init; }
    public required List<string> RejectedModules { get; init; }
    public required List<string> Files { get; init; }
    public required ForgeProjectState State { get; init; }
}

/// <summary>
/// Yapılandırılmış manifestten geçerli bir Unreal Engine C++ proje klasörü üretir.
/// .uasset/.umap üretmez: haritalar daha sonra Editor otomasyonuyla oluşturulur.
/// </summary>
public sealed class ProjectGenerator(TemplateLibrary library)
{
    public static string ForgeVersion => typeof(ProjectGenerator).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public GenerationResult Generate(GameManifest manifest, string parentDir, string engineAssociation, string? projectNameOverride = null, string? folderName = null)
    {
        var errors = manifest.Validate();
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
        var name = projectNameOverride ?? (string.IsNullOrWhiteSpace(manifest.ProjectName) ? ProjectNameNormalizer.Normalize(manifest.DisplayName) : manifest.ProjectName);
        var nameErrors = ProjectNameNormalizer.Validate(name);
        if (nameErrors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, nameErrors));
        if (string.IsNullOrWhiteSpace(engineAssociation)) throw new ArgumentException(Loc.T("Motor sürümü seçilmedi.", "No engine selected."));

        if (folderName is not null && (folderName.Length == 0 || folderName.IndexOfAny(Path.GetInvalidFileNameChars().Concat(['\\', '/', ':']).ToArray()) >= 0))
            throw new ArgumentException(Loc.T("Geçersiz klasör adı.", "Invalid folder name."));
        var finalDir = Path.GetFullPath(Path.Combine(parentDir, folderName ?? name));
        if (Directory.Exists(finalDir) || File.Exists(finalDir)) throw new FolderConflictException(finalDir);
        Directory.CreateDirectory(parentDir);

        var template = GameCatalog.FindTemplate(manifest.TemplateId)!;
        var (modules, rejected) = ModuleCatalog.Resolve(template.DefaultModules.Concat(manifest.Modules));
        var enabled = new HashSet<string>(modules);
        if (manifest.Camera == CameraMode.FirstPerson) enabled.Add("first-person"); else enabled.Add("third-person");
        if (manifest.Players != PlayerMode.SinglePlayer) enabled.Add("multiplayer");

        // Geçici klasörde üret, en sonda tek hamlede taşı: yarım proje bırakmaz.
        var staging = Path.Combine(parentDir, $".forge-staging-{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var tokens = Tokens(name, manifest);
            void Write(string rel, string content)
            {
                var full = Path.Combine(staging, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, content.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(SourceEncoding.NeedsBom(full)));
                files[rel.Replace('\\', '/')] = FileHasher.Sha256OfString(File.ReadAllText(full));
            }

            Write($"{name}.uproject", UProject(name, manifest, engineAssociation, modules));
            Write("Config/DefaultEngine.ini", DefaultEngineIni(name, manifest, modules));
            Write("Config/DefaultGame.ini", DefaultGameIni(name, manifest));
            Write("Config/DefaultInput.ini", DefaultInputIni());
            Write("Config/DefaultEditor.ini", "[/Script/UnrealEd.EditorEngine]\n");
            Write($"Source/{name}.Target.cs", TargetCs(name, "Game", ""));
            Write($"Source/{name}Editor.Target.cs", TargetCs(name, "Editor", "Editor"));
            Write($"Source/{name}/{name}.Build.cs", BuildCs(name, modules));

            foreach (var id in modules)
            {
                var def = library.LoadModule(id);
                foreach (var f in def.Files)
                {
                    var src = library.ReadModuleFile(id, f.Source);
                    var target = TemplateProcessor.ReplaceTokens(f.Target, tokens);
                    Write(target, TemplateProcessor.Process(src, tokens, enabled));
                }
            }

            Write("Content/.gitkeep", "");
            Write("Plugins/.gitkeep", "");
            Write(".gitignore", GitIgnore);
            Write(".gitattributes", GitAttributes);
            Write("Docs/ProjectPlan.md", ProjectPlan(name, manifest, modules, rejected));
            Write("Docs/forge-manifest.json", manifest.ToJson());

            if (Directory.Exists(library.EditorScriptsDir))
                foreach (var py in Directory.GetFiles(library.EditorScriptsDir, "*.py"))
                    Write($"Scripts/Forge/{Path.GetFileName(py)}", File.ReadAllText(py));

            var state = new ForgeProjectState
            {
                ProjectName = name,
                ForgeVersion = ForgeVersion,
                CreatedUtc = DateTime.UtcNow,
                EngineAssociation = engineAssociation,
                Manifest = manifest,
                InstalledModules = modules,
                GeneratedFiles = files,
            };
            state.Save(staging);

            Directory.Move(staging, finalDir);
            return new GenerationResult
            {
                ProjectDir = finalDir, UProjectPath = Path.Combine(finalDir, name + ".uproject"), ProjectName = name,
                Modules = modules, RejectedModules = rejected, Files = files.Keys.OrderBy(k => k).ToList(), State = state,
            };
        }
        catch
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch (IOException) { }
            throw;
        }
    }

    public sealed record ModuleUpdateReport(List<string> Written, List<string> Conflicts, List<string> Modules, List<string> Rejected);

    /// <summary>
    /// Var olan bir Forge projesine modül ekler. Forge'un ürettiği ve kullanıcının değiştirmediği dosyalar güncellenir;
    /// değiştirilmiş dosyalar ezilmez, yanına ".forge-new" uzantılı öneri yazılır ve çakışma olarak bildirilir.
    /// Çağırmadan önce proje yedeği alınmalıdır (arayüz bunu otomatik yapar).
    /// </summary>
    public ModuleUpdateReport AddModules(string projectDir, IEnumerable<string> newModules)
    {
        var state = ForgeProjectState.Load(projectDir) ?? throw new InvalidOperationException(Loc.T("Bu klasör Forge ile oluşturulmamış (forge.project.json yok).", "Not a Forge project (no forge.project.json)."));
        var name = state.ProjectName;
        var m = state.Manifest;
        var template = GameCatalog.FindTemplate(m.TemplateId)!;
        var (modules, rejected) = ModuleCatalog.Resolve(template.DefaultModules.Concat(state.InstalledModules).Concat(newModules));
        var enabled = new HashSet<string>(modules) { m.Camera == CameraMode.FirstPerson ? "first-person" : "third-person" };
        if (m.Players != PlayerMode.SinglePlayer) enabled.Add("multiplayer");
        var tokens = Tokens(name, m);
        var written = new List<string>();
        var conflicts = new List<string>();

        void Put(string rel, string content)
        {
            rel = rel.Replace('\\', '/');
            var full = Path.Combine(projectDir, rel);
            content = content.Replace("\r\n", "\n").Replace("\n", "\r\n");
            if (File.Exists(full))
            {
                var current = FileHasher.Sha256OfString(File.ReadAllText(full));
                if (current == FileHasher.Sha256OfString(content)) return;
                if (!state.GeneratedFiles.TryGetValue(rel, out var original) || original != current)
                {
                    File.WriteAllText(full + ".forge-new", content, new UTF8Encoding(SourceEncoding.NeedsBom(full)));
                    conflicts.Add(rel);
                    return;
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            AtomicFile.WriteAllText(full, content, SourceEncoding.NeedsBom(full));
            state.GeneratedFiles[rel] = FileHasher.Sha256OfString(File.ReadAllText(full));
            written.Add(rel);
        }

        Put($"Source/{name}/{name}.Build.cs", BuildCs(name, modules));
        foreach (var id in modules)
        {
            var def = library.LoadModule(id);
            foreach (var f in def.Files)
                Put(TemplateProcessor.ReplaceTokens(f.Target, tokens), TemplateProcessor.Process(library.ReadModuleFile(id, f.Source), tokens, enabled));
        }

        // .uproject: yalnızca eksik plugin girdilerini ekle, diğer alanlara dokunma.
        var up = Path.Combine(projectDir, name + ".uproject");
        if (File.Exists(up))
        {
            var root = JsonNode.Parse(File.ReadAllText(up))!.AsObject();
            var plugins = root["Plugins"] as JsonArray ?? new JsonArray();
            bool changed = false;
            foreach (var p in modules.SelectMany(id => ModuleCatalog.Find(id)!.Plugins))
                if (!plugins.Any(x => (string?)x?["Name"] == p)) { plugins.Add(new JsonObject { ["Name"] = p, ["Enabled"] = true }); changed = true; }
            if (changed) { root["Plugins"] = plugins; AtomicFile.WriteAllText(up, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true })); written.Add(name + ".uproject"); }
        }

        state.InstalledModules = modules;
        state.CppBuild = StepStatus.NotChecked; // kaynak değişti: yeniden derlenmeli
        state.Save(projectDir);
        return new ModuleUpdateReport(written, conflicts, modules, rejected);
    }

    public static Dictionary<string, string> Tokens(string name, GameManifest m) => new()
    {
        ["PROJECT"] = name,
        ["API"] = name.ToUpperInvariant() + "_API",
        ["DISPLAY_NAME"] = m.DisplayName.Replace("\"", "'"),
        ["FIRST_PERSON"] = m.Camera == CameraMode.FirstPerson ? "true" : "false",
        ["FORGE_VERSION"] = ForgeVersion,
    };

    public static string UProject(string name, GameManifest m, string association, IReadOnlyList<string> modules)
    {
        var plugins = new JsonArray
        {
            new JsonObject { ["Name"] = "EnhancedInput", ["Enabled"] = true },
            new JsonObject { ["Name"] = "PythonScriptPlugin", ["Enabled"] = true, ["TargetAllowList"] = new JsonArray("Editor") },
            new JsonObject { ["Name"] = "EditorScriptingUtilities", ["Enabled"] = true, ["TargetAllowList"] = new JsonArray("Editor") },
        };
        foreach (var id in modules)
            foreach (var p in ModuleCatalog.Find(id)!.Plugins)
                plugins.Add(new JsonObject { ["Name"] = p, ["Enabled"] = true });

        var root = new JsonObject
        {
            ["FileVersion"] = 3,
            ["EngineAssociation"] = association,
            ["Category"] = "",
            ["Description"] = m.DisplayName,
            ["Modules"] = new JsonArray(new JsonObject
            {
                ["Name"] = name, ["Type"] = "Runtime", ["LoadingPhase"] = "Default",
                ["AdditionalDependencies"] = new JsonArray("Engine", "CoreUObject"),
            }),
            ["Plugins"] = plugins,
        };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
    }

    public static string BuildCs(string name, IReadOnlyList<string> modules)
    {
        var deps = modules.SelectMany(id => ModuleCatalog.Find(id)!.UnrealModules).Distinct().ToList();
        var sb = new StringBuilder();
        sb.AppendLine("// Unreal Game Forge tarafından üretildi. Bu dosyayı değiştirirseniz Forge yeniden üretmez, size bildirir.");
        sb.AppendLine("using UnrealBuildTool;");
        sb.AppendLine();
        sb.AppendLine($"public class {name} : ModuleRules");
        sb.AppendLine("{");
        sb.AppendLine($"\tpublic {name}(ReadOnlyTargetRules Target) : base(Target)");
        sb.AppendLine("\t{");
        sb.AppendLine("\t\tPCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;");
        sb.AppendLine("\t\tPublicDependencyModuleNames.AddRange(new string[] { " + string.Join(", ", deps.Select(d => $"\"{d}\"")) + " });");
        sb.AppendLine("\t}");
        sb.AppendLine("}");
        return sb.ToString();
    }

    public static string TargetCs(string name, string type, string suffix) =>
        $$"""
        // Unreal Game Forge tarafından üretildi.
        using UnrealBuildTool;
        using System.Collections.Generic;

        public class {{name}}{{suffix}}Target : TargetRules
        {
        	public {{name}}{{suffix}}Target(TargetInfo Target) : base(Target)
        	{
        		Type = TargetType.{{type}};
        		DefaultBuildSettings = BuildSettingsVersion.Latest;
        		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
        		ExtraModuleNames.Add("{{name}}");
        	}
        }

        """;

    public static string DefaultEngineIni(string name, GameManifest m, IReadOnlyList<string> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[/Script/EngineSettings.GameMapsSettings]");
        var map = string.IsNullOrWhiteSpace(m.DefaultMapName) ? "Main" : m.DefaultMapName;
        sb.AppendLine($"GameDefaultMap=/Game/Maps/{map}.{map}");
        sb.AppendLine($"EditorStartupMap=/Game/Maps/{map}.{map}");
        sb.AppendLine($"GlobalDefaultGameMode=/Script/{name}.{name}GameMode");
        sb.AppendLine($"GameInstanceClass=/Script/{name}.{name}GameInstance");
        sb.AppendLine();
        sb.AppendLine("[/Script/WindowsTargetPlatform.WindowsTargetSettings]");
        sb.AppendLine("DefaultGraphicsRHI=DefaultGraphicsRHI_DX12");
        sb.AppendLine();
        sb.AppendLine("[/Script/Engine.RendererSettings]");
        switch (m.Graphics)
        {
            case GraphicsTarget.Low:
                sb.AppendLine("r.DynamicGlobalIlluminationMethod=0");
                sb.AppendLine("r.ReflectionMethod=2");
                sb.AppendLine("r.Shadow.Virtual.Enable=0");
                sb.AppendLine("r.AntiAliasingMethod=2");
                break;
            case GraphicsTarget.Medium:
                sb.AppendLine("r.DynamicGlobalIlluminationMethod=1");
                sb.AppendLine("r.ReflectionMethod=1");
                sb.AppendLine("r.Shadow.Virtual.Enable=0");
                break;
            default:
                sb.AppendLine("r.DynamicGlobalIlluminationMethod=1");
                sb.AppendLine("r.ReflectionMethod=1");
                sb.AppendLine("r.Shadow.Virtual.Enable=1");
                break;
        }
        sb.AppendLine("r.GenerateMeshDistanceFields=True");
        if (modules.Contains("npc"))
        {
            sb.AppendLine();
            sb.AppendLine("[/Script/NavigationSystem.RecastNavMesh]");
            sb.AppendLine("RuntimeGeneration=Dynamic");
        }
        return sb.ToString();
    }

    public static string DefaultGameIni(string name, GameManifest m)
    {
        var cultures = new HashSet<string>(m.SubtitleLanguages) { m.VoiceLanguage, "en" };
        var sb = new StringBuilder();
        sb.AppendLine("[/Script/EngineSettings.GeneralProjectSettings]");
        sb.AppendLine("ProjectID=" + Guid.NewGuid().ToString("N").ToUpperInvariant());
        sb.AppendLine($"ProjectName={m.DisplayName.Replace("\n", " ")}");
        sb.AppendLine($"ProjectDisplayedTitle=NSLOCTEXT(\"[/Script/EngineSettings]\", \"Title\", \"{m.DisplayName.Replace("\"", "'")}\")");
        sb.AppendLine($"ProjectVersion={m.ProjectVersion}");
        if (!string.IsNullOrWhiteSpace(m.CompanyName)) sb.AppendLine($"CompanyName={m.CompanyName}");
        sb.AppendLine();
        sb.AppendLine("[/Script/UnrealEd.ProjectPackagingSettings]");
        sb.AppendLine($"+MapsToCook=(FilePath=\"/Game/Maps/{(string.IsNullOrWhiteSpace(m.DefaultMapName) ? "Main" : m.DefaultMapName)}\")");
        sb.AppendLine("bUseIoStore=True");
        sb.AppendLine("bShareMaterialShaderCode=True");
        foreach (var c in cultures.Where(c => !string.IsNullOrWhiteSpace(c)).OrderBy(c => c)) sb.AppendLine($"+CulturesToStage={c}");
        sb.AppendLine();
        sb.AppendLine("[Internationalization]");
        sb.AppendLine($"Culture={(string.IsNullOrWhiteSpace(m.VoiceLanguage) ? "tr" : m.VoiceLanguage)}");
        return sb.ToString();
    }

    public static string DefaultInputIni() => """
        [/Script/Engine.InputSettings]
        DefaultPlayerInputClass=/Script/EnhancedInput.EnhancedPlayerInput
        DefaultInputComponentClass=/Script/EnhancedInput.EnhancedInputComponent
        bCaptureMouseOnLaunch=True
        DefaultViewportMouseCaptureMode=CapturePermanently_IncludingInitialMouseDown

        """;

    public static string ProjectPlan(string name, GameManifest m, IReadOnlyList<string> modules, IReadOnlyList<string> rejected)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {m.DisplayName} — Proje Planı");
        sb.AppendLine();
        sb.AppendLine($"Unreal proje adı: `{name}`  ");
        sb.AppendLine($"Tür: {GameCatalog.FindGenre(m.GenreId)?.NameTr ?? m.GenreId}  ");
        sb.AppendLine($"Şablon: {GameCatalog.FindTemplate(m.TemplateId)?.NameTr}  ");
        sb.AppendLine($"Kamera: {(m.Camera == CameraMode.FirstPerson ? "Birinci şahıs" : "Üçüncü şahıs")}  ");
        sb.AppendLine($"Mekân: {m.Country} / {m.Region}  ");
        sb.AppendLine($"Dil: oyun {m.GameLanguage}, ses {m.VoiceLanguage}, altyazı {string.Join(", ", m.SubtitleLanguages)}  ");
        if (!string.IsNullOrWhiteSpace(m.Episode)) sb.AppendLine($"Bölüm: {m.Episode}  ");
        sb.AppendLine($"Başlangıç haritası: /Game/Maps/{m.DefaultMapName}");
        if (m.Characters.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Karakterler");
            sb.AppendLine();
            sb.AppendLine("Karakter modelleri üretilmez. Her karakter için Skeletal Mesh ve animasyonlar Dosya Aktarma ile eklenmelidir.");
            sb.AppendLine();
            foreach (var c in m.Characters) sb.AppendLine($"- [ ] {c}: model EKSİK");
        }
        if (m.Environments.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Hedef ortamlar (gerçek 3D varlık gerektirir)");
            sb.AppendLine();
            foreach (var e in m.Environments) sb.AppendLine($"- [ ] {e}: EKSİK");
        }
        sb.AppendLine();
        sb.AppendLine("## Kullanıcının oyun açıklaması");
        sb.AppendLine();
        sb.AppendLine(string.IsNullOrWhiteSpace(m.Description) ? "_(boş)_" : m.Description);
        sb.AppendLine();
        sb.AppendLine("## Projeye kaynak kodu eklenen sistemler");
        sb.AppendLine();
        foreach (var id in modules)
        {
            var info = ModuleCatalog.Find(id)!;
            sb.AppendLine($"- **{info.NameTr}** ({(info.Support == SupportLevel.Experimental ? "deneysel" : "uygulandı")}) — {info.NoteTr}");
        }
        sb.AppendLine();
        sb.AppendLine("## Henüz üretilmeyen / yapılacak gereksinimler");
        sb.AppendLine();
        var reqs = rejected.Select(r => $"Modül bu sürümde yok: {ModuleCatalog.Find(r)?.NameTr ?? r}").Concat(m.Requirements).ToList();
        if (reqs.Count == 0) sb.AppendLine("_(yok)_");
        foreach (var r in reqs) sb.AppendLine($"- [ ] {r}");
        sb.AppendLine();
        sb.AppendLine("## Önemli");
        sb.AppendLine();
        sb.AppendLine("- Karakter, şehir, araç modelleri ve sesler otomatik üretilmez; Dosya Aktarma ile eklenmelidir.");
        sb.AppendLine($"- Harita `Content/Maps/{m.DefaultMapName}.umap` Editor otomasyonuyla oluşturulur; oluşturulana kadar oyun paketlenemez.");
        return sb.ToString();
    }

    public const string GitIgnore = """
        # Unreal Engine
        Binaries/
        DerivedDataCache/
        Intermediate/
        Saved/
        Build/
        .vs/
        .idea/
        *.sln
        *.VC.db
        *.opensdf
        *.sdf
        *.suo
        Plugins/*/Binaries/
        Plugins/*/Intermediate/

        """;

    public const string GitAttributes = """
        * text=auto
        *.uasset filter=lfs diff=lfs merge=lfs -text
        *.umap filter=lfs diff=lfs merge=lfs -text
        *.fbx filter=lfs diff=lfs merge=lfs -text
        *.glb filter=lfs diff=lfs merge=lfs -text
        *.obj filter=lfs diff=lfs merge=lfs -text
        *.png filter=lfs diff=lfs merge=lfs -text
        *.jpg filter=lfs diff=lfs merge=lfs -text
        *.exr filter=lfs diff=lfs merge=lfs -text
        *.wav filter=lfs diff=lfs merge=lfs -text
        *.tga filter=lfs diff=lfs merge=lfs -text

        """;
}
