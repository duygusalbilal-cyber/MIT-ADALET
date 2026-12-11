using System.Text.Json;
using System.Text.Json.Serialization;
using Forge.Core.Domain;

namespace Forge.Core.Projects;

public enum StepStatus { NotChecked, Ready, Warning, Error }

/// <summary>Projenin kökündeki forge.project.json: üretilen dosyaların hash'leri ve son işlemlerin durumu.</summary>
public sealed class ForgeProjectState
{
    public int SchemaVersion { get; set; } = 1;
    public string ProjectName { get; set; } = "";
    public string ForgeVersion { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public string EngineAssociation { get; set; } = "";
    public GameManifest Manifest { get; set; } = new();
    public List<string> InstalledModules { get; set; } = new();
    /// <summary>Göreli yol → üretildiği andaki SHA-256. Kullanıcı dosyayı değiştirdiyse yeniden üretim üzerine yazmaz.</summary>
    public Dictionary<string, string> GeneratedFiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public StepStatus CppBuild { get; set; } = StepStatus.NotChecked;
    public StepStatus MapCreated { get; set; } = StepStatus.NotChecked;
    public StepStatus EditorValidation { get; set; } = StepStatus.NotChecked;
    public StepStatus Package { get; set; } = StepStatus.NotChecked;
    public DateTime? LastBuildUtc { get; set; }
    public DateTime? LastPackageUtc { get; set; }
    public string? LastPackageDir { get; set; }
    public string? LastError { get; set; }
    public List<string> Maps { get; set; } = new();

    public const string FileName = "forge.project.json";

    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static ForgeProjectState? Load(string projectDir)
    {
        var p = Path.Combine(projectDir, FileName);
        if (!File.Exists(p)) return null;
        return JsonSerializer.Deserialize<ForgeProjectState>(File.ReadAllText(p), Json);
    }

    public void Save(string projectDir) => AtomicFile.WriteAllText(Path.Combine(projectDir, FileName), JsonSerializer.Serialize(this, Json));
}

public static class AtomicFile
{
    /// <summary>Önce geçici dosyaya yazar, sonra yerine taşır: yarım yazılmış dosya kalmaz.</summary>
    public static void WriteAllText(string path, string content, bool bom = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp-" + Guid.NewGuid().ToString("N")[..8];
        File.WriteAllText(tmp, content, new System.Text.UTF8Encoding(bom));
        File.Move(tmp, path, overwrite: true);
    }
}

public static class SourceEncoding
{
    /// <summary>MSVC'nin Türkçe yorumları sistem kod sayfasıyla yanlış okumaması için C++/C# kaynakları UTF-8 BOM ile yazılır.</summary>
    public static bool NeedsBom(string path) => Path.GetExtension(path).ToLowerInvariant() is ".h" or ".cpp" or ".hpp" or ".inl" or ".cs";
}
