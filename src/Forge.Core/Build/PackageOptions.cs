using Forge.Core.Domain;

namespace Forge.Core.Build;

public enum BuildConfig { Development, Shipping }

public sealed class PackageOptions
{
    public required string UProjectPath { get; init; }
    public required string OutputDir { get; init; }
    public BuildConfig Config { get; init; } = BuildConfig.Development;
    public string Platform { get; init; } = "Win64";
    public bool Pak { get; init; } = true;
    public bool Prereqs { get; init; } = true;
    public bool Clean { get; init; }
    public bool IsCppProject { get; init; } = true;
}

public enum PackageStage { NotStarted, Build, Cook, Stage, Package, Archive, Done, Failed }

/// <summary>Unreal Automation Tool BuildCookRun komut satırını oluşturur ve log satırlarından aşamayı izler.</summary>
public static class BuildCookRun
{
    public static List<string> Arguments(PackageOptions o)
    {
        if (o.Platform != "Win64") throw new NotSupportedException(Loc.T("Yalnızca Win64 destekleniyor.", "Only Win64 is supported."));
        var a = new List<string>
        {
            "BuildCookRun",
            $"-project={o.UProjectPath}",
            "-noP4",
            $"-platform={o.Platform}",
            $"-clientconfig={o.Config}",
            $"-serverconfig={o.Config}",
            "-cook", "-allmaps", "-stage", "-package", "-archive",
            $"-archivedirectory={o.OutputDir}",
            "-utf8output", "-unattended", "-nocompileeditor",
        };
        if (o.IsCppProject) a.Insert(5, "-build"); else a.Add("-nocompile");
        if (o.Pak) a.Add("-pak");
        if (o.Prereqs) a.Add("-prereqs");
        if (o.Clean) a.Add("-clean");
        if (o.Config == BuildConfig.Shipping) a.Add("-nodebuginfo");
        return a;
    }

    /// <summary>Tek bir UAT log satırından yeni aşamayı çıkarır; değişiklik yoksa null.</summary>
    public static PackageStage? DetectStage(string line)
    {
        if (line.Contains("BUILD COMMAND STARTED", StringComparison.Ordinal)) return PackageStage.Build;
        if (line.Contains("COOK COMMAND STARTED", StringComparison.Ordinal)) return PackageStage.Cook;
        if (line.Contains("STAGE COMMAND STARTED", StringComparison.Ordinal)) return PackageStage.Stage;
        if (line.Contains("PACKAGE COMMAND STARTED", StringComparison.Ordinal)) return PackageStage.Package;
        if (line.Contains("ARCHIVE COMMAND STARTED", StringComparison.Ordinal)) return PackageStage.Archive;
        if (line.Contains("BUILD SUCCESSFUL", StringComparison.Ordinal)) return PackageStage.Done;
        if (line.Contains("BUILD FAILED", StringComparison.Ordinal)) return PackageStage.Failed;
        return null;
    }

    /// <summary>"AutomationTool exiting with ExitCode=25 (Error_UnknownCookFailure)" satırından kodu çıkarır.</summary>
    public static (int Code, string Name)? ParseExitCode(string line)
    {
        const string marker = "ExitCode=";
        int i = line.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0 || !line.Contains("AutomationTool", StringComparison.OrdinalIgnoreCase)) return null;
        int s = i + marker.Length, e = s;
        while (e < line.Length && (char.IsDigit(line[e]) || (e == s && line[e] == '-'))) e++;
        if (!int.TryParse(line[s..e], out var code)) return null;
        string name = "";
        int p = line.IndexOf('(', e), q = p >= 0 ? line.IndexOf(')', p) : -1;
        if (p >= 0 && q > p) name = line[(p + 1)..q];
        return (code, name);
    }
}

/// <summary>Paketleme sonrası çıktı klasörünü denetler. Tek bir EXE'nin oyunun tamamı olduğunu varsaymaz.</summary>
public static class PackageVerifier
{
    public sealed record Result(bool Ok, string? ExePath, List<(string Check, bool Pass, string Detail)> Checks);

    public static Result Verify(string archiveDir, string projectName, bool pak)
    {
        var checks = new List<(string, bool, string)>();
        var winDir = new[] { "Windows", "WindowsNoEditor", "Win64" }.Select(d => Path.Combine(archiveDir, d)).FirstOrDefault(Directory.Exists) ?? archiveDir;
        string? exe = null;
        if (Directory.Exists(winDir))
        {
            var direct = Path.Combine(winDir, projectName + ".exe");
            exe = File.Exists(direct) ? direct : Directory.EnumerateFiles(winDir, projectName + "*.exe", SearchOption.TopDirectoryOnly).FirstOrDefault();
        }
        checks.Add((Loc.T("Başlatıcı EXE", "Launcher EXE"), exe is not null, exe ?? Loc.T("Bulunamadı", "Not found")));

        var binDir = Path.Combine(winDir, projectName, "Binaries", "Win64");
        var realExe = Directory.Exists(binDir) ? Directory.EnumerateFiles(binDir, "*.exe").FirstOrDefault() : null;
        checks.Add((Loc.T("Oyun ikili dosyası (Binaries/Win64)", "Game binary (Binaries/Win64)"), realExe is not null, realExe ?? binDir));

        var contentDir = Path.Combine(winDir, projectName, "Content");
        if (pak)
        {
            var paks = Directory.Exists(Path.Combine(contentDir, "Paks")) ? Directory.GetFiles(Path.Combine(contentDir, "Paks"), "*.*").Where(f => f.EndsWith(".pak") || f.EndsWith(".utoc") || f.EndsWith(".ucas")).ToList() : new();
            checks.Add((Loc.T("Paketlenmiş içerik (.pak/.utoc/.ucas)", "Packaged content (.pak/.utoc/.ucas)"), paks.Count > 0, $"{paks.Count} " + Loc.T("dosya", "files")));
        }
        else
        {
            var maps = Directory.Exists(contentDir) ? Directory.EnumerateFiles(contentDir, "*.umap", SearchOption.AllDirectories).Count() : 0;
            checks.Add((Loc.T("Cook edilmiş haritalar", "Cooked maps"), maps > 0, $"{maps} .umap"));
        }
        var engineDir = Path.Combine(winDir, "Engine");
        checks.Add((Loc.T("Motor çalışma dosyaları (Engine/)", "Engine runtime files (Engine/)"), Directory.Exists(engineDir), engineDir));
        return new Result(checks.All(c => c.Item2), exe, checks);
    }
}
