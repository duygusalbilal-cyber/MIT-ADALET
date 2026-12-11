using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Forge.Core.Domain;

namespace Forge.Core.Diagnostics;

public enum OperationResult { Running, Success, Failed, Cancelled }

/// <summary>Her işlemin kaydı: başlangıç/bitiş, proje, hedef, sonuç, dosyalar, log, hata kodları, öneriler.</summary>
public sealed class OperationRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "";
    public string Project { get; set; } = "";
    public string TargetDir { get; set; } = "";
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedUtc { get; set; }
    public OperationResult Result { get; set; } = OperationResult.Running;
    public List<string> Files { get; set; } = new();
    public List<string> ErrorCodes { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
    public string? Error { get; set; }
    [JsonIgnore] public List<string> Log { get; } = new();
    public string? LogFile { get; set; }
}

public static class Redact
{
    private static readonly Regex Tokens = new(@"(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|(?<=https://)[^/@\s]+(?=@))", RegexOptions.Compiled);

    public static string Secrets(string s) => Tokens.Replace(s, "***");

    /// <summary>Paylaşılabilir raporlar için kullanıcı adı içeren yolları ve jetonları maskeler.</summary>
    public static string ForSharing(string s)
    {
        s = Secrets(s);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 3) s = s.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        var user = Environment.UserName;
        if (user.Length > 2) s = Regex.Replace(s, @"(?<=[\\/]Users[\\/])" + Regex.Escape(user) + @"(?=[\\/])", "<user>", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"(?<=\\\\)[A-Za-z0-9\-_.]+(?=\\)", "<host>"); // UNC sunucu adı
        return s;
    }
}

public sealed class OperationLog
{
    public string Dir { get; }
    private readonly object _lock = new();
    public event Action<OperationRecord>? Changed;

    public OperationLog(string? dir = null)
    {
        Dir = dir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UnrealGameForge", "logs");
        Directory.CreateDirectory(Dir);
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, Converters = { new JsonStringEnumConverter() } };

    public OperationRecord Start(string name, string project, string target)
    {
        var r = new OperationRecord { Name = name, Project = project, TargetDir = target };
        r.LogFile = Path.Combine(Dir, $"{r.StartedUtc:yyyyMMdd_HHmmss}_{r.Id}.log");
        Changed?.Invoke(r);
        return r;
    }

    public void Line(OperationRecord r, string line)
    {
        var safe = Redact.Secrets(line);
        lock (_lock)
        {
            r.Log.Add(safe);
            File.AppendAllText(r.LogFile!, safe + Environment.NewLine, Encoding.UTF8);
        }
    }

    public void Finish(OperationRecord r, OperationResult result, string? error = null)
    {
        r.Result = result;
        r.Error = error is null ? null : Redact.Secrets(error);
        r.FinishedUtc = DateTime.UtcNow;
        if (r.Log.Count > 0)
        {
            var issues = LogAnalyzer.Analyze(r.Log).Where(i => i.Severity == "Hata").ToList();
            foreach (var s in issues.Select(i => i.Suggestion).Where(s => s.Length > 0).Distinct().Take(8)) r.Suggestions.Add(s);
        }
        lock (_lock) File.AppendAllText(Path.Combine(Dir, "operations.jsonl"), JsonSerializer.Serialize(r, Json) + Environment.NewLine, Encoding.UTF8);
        Changed?.Invoke(r);
    }

    public List<OperationRecord> Recent(int max = 200)
    {
        var p = Path.Combine(Dir, "operations.jsonl");
        if (!File.Exists(p)) return new();
        var list = new List<OperationRecord>();
        foreach (var l in File.ReadLines(p).Reverse().Take(max))
        {
            try { if (JsonSerializer.Deserialize<OperationRecord>(l, Json) is { } r) list.Add(r); } catch (JsonException) { }
        }
        return list;
    }

    /// <summary>Seçilen işlem(ler)i maskelenmiş ZIP rapor olarak dışa aktarır.</summary>
    public static void ExportZip(IEnumerable<OperationRecord> records, string zipPath)
    {
        using var fs = new FileStream(zipPath, FileMode.Create);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        var summary = new StringBuilder();
        summary.AppendLine("Unreal Game Forge — " + Loc.T("Hata raporu", "Error report"));
        summary.AppendLine($"{Loc.T("Oluşturulma", "Created")}: {DateTime.Now:G}");
        summary.AppendLine($"OS: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        summary.AppendLine();
        foreach (var r in records)
        {
            summary.AppendLine($"## {r.Name} [{r.Result}]");
            summary.AppendLine($"{Loc.T("Proje", "Project")}: {r.Project}");
            summary.AppendLine($"{Loc.T("Hedef", "Target")}: {Redact.ForSharing(r.TargetDir)}");
            summary.AppendLine($"{Loc.T("Başlangıç", "Start")}: {r.StartedUtc.ToLocalTime():G}  {Loc.T("Bitiş", "End")}: {r.FinishedUtc?.ToLocalTime():G}");
            if (r.Error is not null) summary.AppendLine($"{Loc.T("Hata", "Error")}: {Redact.ForSharing(r.Error)}");
            foreach (var c in r.ErrorCodes) summary.AppendLine($"  code: {c}");
            foreach (var s in r.Suggestions) summary.AppendLine($"  → {s}");
            summary.AppendLine();
            if (r.LogFile is not null && File.Exists(r.LogFile))
            {
                var e = zip.CreateEntry("logs/" + Path.GetFileName(r.LogFile));
                using var w = new StreamWriter(e.Open(), Encoding.UTF8);
                foreach (var line in File.ReadLines(r.LogFile)) w.WriteLine(Redact.ForSharing(line));
            }
        }
        var se = zip.CreateEntry("summary.txt");
        using (var w = new StreamWriter(se.Open(), Encoding.UTF8)) w.Write(summary.ToString());
    }
}
