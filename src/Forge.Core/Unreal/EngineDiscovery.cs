using System.Text.Json;
using Forge.Core.Domain;
using Microsoft.Win32;

namespace Forge.Core.Unreal;

public sealed record EngineVersion(int Major, int Minor, int Patch, int Changelist = 0, string BranchName = "") : IComparable<EngineVersion>
{
    public string Short => $"{Major}.{Minor}";
    public override string ToString() => $"{Major}.{Minor}.{Patch}";
    public int CompareTo(EngineVersion? o) => o is null ? 1 : (Major, Minor, Patch).CompareTo((o.Major, o.Minor, o.Patch));
}

public enum EngineSourceKind { Launcher, Registry, SourceBuild, Manual }

public sealed class EngineInstallation
{
    public required string RootDir { get; init; }
    public required EngineVersion Version { get; init; }
    /// <summary>.uproject içindeki EngineAssociation değeri: Launcher kurulumu için "5.4", kaynak derlemesi için {GUID}.</summary>
    public required string Association { get; init; }
    public EngineSourceKind Source { get; init; }

    public string EngineDir => Path.Combine(RootDir, "Engine");
    public string EditorExe => Path.Combine(EngineDir, "Binaries", "Win64", "UnrealEditor.exe");
    public string EditorCmdExe => Path.Combine(EngineDir, "Binaries", "Win64", "UnrealEditor-Cmd.exe");
    public string RunUatBat => Path.Combine(EngineDir, "Build", "BatchFiles", "RunUAT.bat");
    public string BuildBat => Path.Combine(EngineDir, "Build", "BatchFiles", "Build.bat");
    public bool HasEditor => File.Exists(EditorExe);
    public bool HasEditorCmd => File.Exists(EditorCmdExe);
    public bool HasUat => File.Exists(RunUatBat);
    public bool HasBuildBat => File.Exists(BuildBat);
    public bool IsSupported => Version.Major == 5 && Version.Minor >= 1;
    public string Display => $"UE {Version} ({Source}) — {RootDir}";
}

/// <summary>Kurulu Unreal Engine sürümlerini bulur. Hiçbir şey kurmaz.</summary>
public static class EngineDiscovery
{
    public const string LauncherInstalledDat = @"C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat";

    /// <summary>Engine/Build/Build.version (JSON) dosyasını okur.</summary>
    public static EngineVersion? ReadBuildVersion(string engineRoot)
    {
        var path = Path.Combine(engineRoot, "Engine", "Build", "Build.version");
        if (!File.Exists(path)) return null;
        try { return ParseBuildVersion(File.ReadAllText(path)); }
        catch (Exception) { return null; }
    }

    public static EngineVersion ParseBuildVersion(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        int Get(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        string branch = r.TryGetProperty("BranchName", out var b) ? b.GetString() ?? "" : "";
        if (!r.TryGetProperty("MajorVersion", out _)) throw new InvalidDataException("Build.version içinde MajorVersion yok.");
        return new EngineVersion(Get("MajorVersion"), Get("MinorVersion"), Get("PatchVersion"), Get("Changelist"), branch);
    }

    /// <summary>Epic Games Launcher'ın LauncherInstalled.dat (JSON) dosyasından UE_x.y kayıtlarını çıkarır.</summary>
    public static List<(string AppName, string InstallLocation)> ParseLauncherInstalled(string json)
    {
        var list = new List<(string, string)>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("InstallationList", out var arr) || arr.ValueKind != JsonValueKind.Array) return list;
        foreach (var e in arr.EnumerateArray())
        {
            var app = e.TryGetProperty("AppName", out var a) ? a.GetString() ?? "" : "";
            var loc = e.TryGetProperty("InstallLocation", out var l) ? l.GetString() ?? "" : "";
            if (app.StartsWith("UE_", StringComparison.OrdinalIgnoreCase) && loc.Length > 0) list.Add((app, loc));
        }
        return list;
    }

    public static List<EngineInstallation> DiscoverAll(IEnumerable<string>? manualRoots = null)
    {
        var found = new List<EngineInstallation>();
        void Add(string root, string association, EngineSourceKind kind)
        {
            try
            {
                root = Path.GetFullPath(root.Trim().Trim('"'));
                if (found.Any(f => string.Equals(f.RootDir, root, StringComparison.OrdinalIgnoreCase))) return;
                var v = ReadBuildVersion(root);
                if (v is null) return; // Build.version yoksa geçerli motor kabul edilmez.
                if (kind != EngineSourceKind.SourceBuild && kind != EngineSourceKind.Manual) association = v.Short;
                found.Add(new EngineInstallation { RootDir = root, Version = v, Association = association, Source = kind });
            }
            catch (Exception) { /* erişilemeyen yol atlanır */ }
        }

        if (File.Exists(LauncherInstalledDat))
        {
            try
            {
                foreach (var (_, loc) in ParseLauncherInstalled(File.ReadAllText(LauncherInstalledDat)))
                    Add(loc, "", EngineSourceKind.Launcher);
            }
            catch (Exception) { }
        }

        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EpicGames\Unreal Engine");
                if (key is not null)
                    foreach (var name in key.GetSubKeyNames())
                    {
                        using var sub = key.OpenSubKey(name);
                        if (sub?.GetValue("InstalledDirectory") is string dir) Add(dir, name, EngineSourceKind.Registry);
                    }
            }
            catch (Exception) { }
            try
            {
                using var builds = Registry.CurrentUser.OpenSubKey(@"Software\Epic Games\Unreal Engine\Builds");
                if (builds is not null)
                    foreach (var guid in builds.GetValueNames())
                        if (builds.GetValue(guid) is string dir) Add(dir, guid, EngineSourceKind.SourceBuild);
            }
            catch (Exception) { }
        }

        foreach (var m in manualRoots ?? Array.Empty<string>())
            Add(m, "", EngineSourceKind.Manual);

        // Manuel eklenenlerin association'ı: Launcher biçimi (x.y) kullanılır; Editor bunu kayıt defterinden çözer.
        for (int i = 0; i < found.Count; i++)
            if (found[i].Source == EngineSourceKind.Manual && string.IsNullOrEmpty(found[i].Association))
                found[i] = new EngineInstallation { RootDir = found[i].RootDir, Version = found[i].Version, Association = found[i].Version.Short, Source = EngineSourceKind.Manual };

        return found.OrderByDescending(f => f.Version).ToList();
    }

    public static EngineInstallation? Match(IEnumerable<EngineInstallation> engines, string association) =>
        engines.FirstOrDefault(e => string.Equals(e.Association, association, StringComparison.OrdinalIgnoreCase))
        ?? engines.FirstOrDefault(e => e.Version.Short == association);

    /// <summary>Uyumluluk matrisi: bu sürümün ürettiği kod hangi motorla hangi durumda.</summary>
    public static (SupportLevel Level, string Message) Compatibility(EngineVersion v)
    {
        if (v.Major < 5) return (SupportLevel.NotImplemented, Loc.T("UE4 desteklenmez.", "UE4 is not supported."));
        if (v.Minor == 0) return (SupportLevel.NotImplemented, Loc.T("UE 5.0 desteklenmez (EngineIncludeOrderVersion.Latest yok).", "UE 5.0 is not supported."));
        return (SupportLevel.Experimental, Loc.T(
            $"UE {v.Short}: üretilen kod 5.1+ API'lerine göre yazıldı; bu sürümle gerçek derleme doğrulaması yapılana kadar 'doğrulanmadı' kabul edilir.",
            $"UE {v.Short}: generated code targets 5.1+ APIs; treated as 'unverified' until a real build passes."));
    }
}
