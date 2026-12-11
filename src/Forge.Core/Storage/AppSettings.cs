using System.Text.Json;
using System.Text.Json.Serialization;
using Forge.Core.Domain;
using Forge.Core.Projects;

namespace Forge.Core.Storage;

public sealed class ProjectEntry
{
    public string Dir { get; set; } = "";
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string GenreId { get; set; } = "";
    public DateTime? LastOpenedUtc { get; set; }
    public DateTime? LastBackupUtc { get; set; }
}

/// <summary>%LOCALAPPDATA%\UnrealGameForge\settings.json</summary>
public sealed class AppSettings
{
    public UiLanguage Language { get; set; } = UiLanguage.Turkish;
    public string DefaultProjectsDir { get; set; } = OperatingSystem.IsWindows() ? @"C:\Projects" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "UnrealProjects");
    public string BackupDir { get; set; } = Backup.BackupService.DefaultBackupRoot;
    public string? SelectedEngineRoot { get; set; }
    public List<string> ManualEngineRoots { get; set; } = new();
    public List<ProjectEntry> Projects { get; set; } = new();
    public bool FirstRunCompleted { get; set; }
    public bool CheckUpdates { get; set; } = true;
    public bool AutoBackupBeforeImport { get; set; } = true;
    public string SelectedProfileId { get; set; } = Domain.GameProfiles.MitId;
    public string MitProjectDir { get; set; } = OperatingSystem.IsWindows() ? @"C:\Projects\MIT-GAME" : "";

    public static string AppDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UnrealGameForge");
    public static string DefaultPath => Path.Combine(AppDataDir, "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static AppSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (File.Exists(path)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json) ?? new AppSettings();
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true);
        }
        var s = new AppSettings();
        return s;
    }

    public void Save(string? path = null) => AtomicFile.WriteAllText(path ?? DefaultPath, JsonSerializer.Serialize(this, Json));

    public ProjectEntry Register(string dir)
    {
        dir = Path.GetFullPath(dir);
        var e = Projects.FirstOrDefault(p => string.Equals(p.Dir, dir, StringComparison.OrdinalIgnoreCase));
        if (e is null) { e = new ProjectEntry { Dir = dir }; Projects.Add(e); }
        var st = ForgeProjectState.Load(dir);
        e.Name = st?.ProjectName ?? Path.GetFileNameWithoutExtension(Directory.GetFiles(dir, "*.uproject").FirstOrDefault() ?? dir);
        e.DisplayName = st?.Manifest.DisplayName ?? e.Name;
        e.GenreId = st?.Manifest.GenreId ?? "";
        e.LastOpenedUtc = DateTime.UtcNow;
        return e;
    }
}
