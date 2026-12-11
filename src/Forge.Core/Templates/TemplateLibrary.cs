using System.Text.Json;

namespace Forge.Core.Templates;

public sealed class ModuleTemplateFile
{
    public string Source { get; set; } = "";   // modules/<id>/ altındaki dosya
    public string Target { get; set; } = "";   // proje köküne göre hedef; {{PROJECT}} içerebilir
}

public sealed class ModuleTemplateDefinition
{
    public string Id { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string MinEngine { get; set; } = "5.1";
    public List<ModuleTemplateFile> Files { get; set; } = new();
    public List<string> TestScenarios { get; set; } = new();
    public List<string> SetupSteps { get; set; } = new();
}

/// <summary>Diskteki templates/ klasörünü okur (uygulama çıktısının yanına kopyalanır).</summary>
public sealed class TemplateLibrary
{
    public string Root { get; }

    public TemplateLibrary(string root)
    {
        Root = root;
        if (!Directory.Exists(Path.Combine(root, "modules")))
            throw new DirectoryNotFoundException($"Şablon klasörü bulunamadı: {Path.Combine(root, "modules")}");
    }

    public static TemplateLibrary FromAppDirectory()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir, "templates");
            if (Directory.Exists(Path.Combine(candidate, "modules"))) return new TemplateLibrary(candidate);
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        }
        throw new DirectoryNotFoundException("templates/modules klasörü uygulama dizininde bulunamadı.");
    }

    public ModuleTemplateDefinition LoadModule(string id)
    {
        var path = Path.Combine(Root, "modules", id, "module.json");
        if (!File.Exists(path)) throw new FileNotFoundException($"Modül tanımı yok: {id}", path);
        var def = JsonSerializer.Deserialize<ModuleTemplateDefinition>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                  ?? throw new InvalidDataException(path);
        def.Id = id;
        return def;
    }

    public string ReadModuleFile(string moduleId, string source) =>
        File.ReadAllText(Path.Combine(Root, "modules", moduleId, source));

    public string ReadShared(string relative) => File.ReadAllText(Path.Combine(Root, relative));

    /// <summary>Editor Python betikleri. Depoda unreal/EditorScripts, yayında templates/editor-scripts.</summary>
    public string EditorScriptsDir
    {
        get
        {
            var packaged = Path.Combine(Root, "editor-scripts");
            if (Directory.Exists(packaged)) return packaged;
            return Path.GetFullPath(Path.Combine(Root, "..", "unreal", "EditorScripts"));
        }
    }
}
