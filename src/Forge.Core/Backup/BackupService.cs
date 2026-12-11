using System.IO.Compression;
using System.Text.Json;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Projects;

namespace Forge.Core.Backup;

public sealed class BackupManifest
{
    public int SchemaVersion { get; set; } = 1;
    public string ProjectName { get; set; } = "";
    public string SourceDir { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public string Description { get; set; } = "";
    public string Kind { get; set; } = "full";
    public Dictionary<string, string> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public long TotalBytes { get; set; }
}

public sealed record BackupInfo(string ZipPath, BackupManifest Manifest, long ZipBytes);

/// <summary>
/// Tam proje yedeği (ZIP + SHA-256 manifest). Binaries/Intermediate/Saved/DerivedDataCache gibi yeniden üretilebilir
/// klasörler hariç tutulur. Artımlı yedek bu sürümde YOK.
/// </summary>
public static class BackupService
{
    public static readonly string[] ExcludedDirs = ["Binaries", "Intermediate", "Saved", "DerivedDataCache", ".vs", ".git", ".idea", "Build"];
    public const string ManifestEntry = "forge-backup.json";

    public static string DefaultBackupRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UnrealGameForge", "Backups");

    public static IEnumerable<string> ProjectFiles(string projectDir)
    {
        var root = Path.GetFullPath(projectDir);
        var opts = new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var dir = stack.Pop();
            foreach (var f in Directory.EnumerateFiles(dir, "*", opts))
                if (!f.EndsWith(".part") && !Path.GetFileName(f).Contains(".tmp-")) yield return f;
            foreach (var d in Directory.EnumerateDirectories(dir, "*", opts))
            {
                var rel = Path.GetRelativePath(root, d).Replace('\\', '/');
                var top = rel.Split('/')[0];
                var name = Path.GetFileName(d);
                if (rel.IndexOf('/') < 0 && ExcludedDirs.Contains(top, StringComparer.OrdinalIgnoreCase)) continue;
                if (name is "Binaries" or "Intermediate" && rel.StartsWith("Plugins/", StringComparison.OrdinalIgnoreCase)) continue;
                stack.Push(d);
            }
        }
    }

    public static async Task<BackupInfo> CreateAsync(string projectDir, string backupRoot, string description, IProgress<double>? progress, CancellationToken ct)
    {
        var state = ForgeProjectState.Load(projectDir);
        var name = state?.ProjectName ?? new DirectoryInfo(projectDir).Name;
        var files = ProjectFiles(projectDir).ToList();
        long total = files.Sum(f => new FileInfo(f).Length), done = 0;
        var dir = Path.Combine(backupRoot, name);
        Directory.CreateDirectory(dir);
        var zipPath = Path.Combine(dir, $"{name}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.zip");
        var part = zipPath + ".part";
        var manifest = new BackupManifest { ProjectName = name, SourceDir = Path.GetFullPath(projectDir), CreatedUtc = DateTime.UtcNow, Description = description, TotalBytes = total };
        try
        {
            using (var fs = new FileStream(part, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var buf = new byte[1 << 20];
                foreach (var f in files)
                {
                    ct.ThrowIfCancellationRequested();
                    var rel = Path.GetRelativePath(projectDir, f).Replace('\\', '/');
                    var entry = zip.CreateEntry(rel, IsCompressible(f) ? CompressionLevel.Fastest : CompressionLevel.NoCompression);
                    entry.LastWriteTime = File.GetLastWriteTime(f);
                    using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                    await using (var src = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, true))
                    await using (var dst = entry.Open())
                    {
                        int n;
                        while ((n = await src.ReadAsync(buf, ct)) > 0)
                        {
                            sha.AppendData(buf, 0, n);
                            await dst.WriteAsync(buf.AsMemory(0, n), ct);
                            done += n;
                            progress?.Report(total == 0 ? 1 : (double)done / total);
                        }
                    }
                    manifest.Files[rel] = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
                }
                var m = zip.CreateEntry(ManifestEntry);
                await using var ms = m.Open();
                await JsonSerializer.SerializeAsync(ms, manifest, new JsonSerializerOptions { WriteIndented = true }, ct);
            }
            File.Move(part, zipPath);
        }
        catch
        {
            try { File.Delete(part); } catch (IOException) { }
            throw;
        }
        return new BackupInfo(zipPath, manifest, new FileInfo(zipPath).Length);
    }

    private static bool IsCompressible(string f) => Path.GetExtension(f).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".zip" or ".mp4" or ".ogg");

    public static BackupManifest ReadManifest(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var e = zip.GetEntry(ManifestEntry) ?? throw new InvalidDataException(Loc.T("Yedek manifesti yok.", "Backup manifest missing."));
        using var s = e.Open();
        return JsonSerializer.Deserialize<BackupManifest>(s) ?? throw new InvalidDataException("manifest");
    }

    public static List<BackupInfo> List(string backupRoot, string? projectName = null)
    {
        var res = new List<BackupInfo>();
        if (!Directory.Exists(backupRoot)) return res;
        var dirs = projectName is null ? Directory.GetDirectories(backupRoot) : [Path.Combine(backupRoot, projectName)];
        foreach (var d in dirs.Where(Directory.Exists))
            foreach (var z in Directory.GetFiles(d, "*.zip"))
            {
                try { res.Add(new BackupInfo(z, ReadManifest(z), new FileInfo(z).Length)); }
                catch (Exception) { /* bozuk yedek listede gösterilmez; doğrulama bunu raporlar */ }
            }
        return res.OrderByDescending(b => b.Manifest.CreatedUtc).ToList();
    }

    /// <summary>Her dosyanın SHA-256'sını manifestle karşılaştırır. Boş liste = sağlam.</summary>
    public static async Task<List<string>> VerifyAsync(string zipPath, CancellationToken ct)
    {
        var problems = new List<string>();
        BackupManifest m;
        try { m = ReadManifest(zipPath); }
        catch (Exception ex) { return [ex.Message]; }
        using var zip = ZipFile.OpenRead(zipPath);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (e.FullName == ManifestEntry || e.FullName.EndsWith('/')) continue;
            seen.Add(e.FullName);
            if (!m.Files.TryGetValue(e.FullName, out var expected)) { problems.Add(Loc.T($"Manifestte olmayan dosya: {e.FullName}", $"Not in manifest: {e.FullName}")); continue; }
            try
            {
                await using var s = e.Open();
                var h = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(s, ct)).ToLowerInvariant();
                if (h != expected) problems.Add(Loc.T($"Hash uyuşmuyor: {e.FullName}", $"Hash mismatch: {e.FullName}"));
            }
            catch (InvalidDataException) { problems.Add(Loc.T($"Bozuk veri: {e.FullName}", $"Corrupt data: {e.FullName}")); }
        }
        foreach (var missing in m.Files.Keys.Where(k => !seen.Contains(k))) problems.Add(Loc.T($"Eksik dosya: {missing}", $"Missing file: {missing}"));
        return problems;
    }

    /// <summary>
    /// Yedeği geri yükler. Hedef klasör varsa önce mevcut durumun güvenlik yedeği alınır, sonra
    /// yedek geçici klasöre açılıp doğrulanır ve ancak bundan sonra hedef ile yer değiştirilir.
    /// </summary>
    public static async Task<(string RestoredDir, BackupInfo? SafetyBackup)> RestoreAsync(string zipPath, string targetDir, string backupRoot, CancellationToken ct)
    {
        var problems = await VerifyAsync(zipPath, ct);
        if (problems.Count > 0) throw new InvalidDataException(Loc.T("Yedek bütünlük denetiminden geçmedi:\n", "Backup failed integrity check:\n") + string.Join("\n", problems.Take(20)));
        targetDir = Path.GetFullPath(targetDir);
        var parent = Path.GetDirectoryName(targetDir)!;
        var temp = Path.Combine(parent, $".forge-restore-{Guid.NewGuid():N}");
        await SafeZip.ExtractAsync(zipPath, temp, null, ct);
        File.Delete(Path.Combine(temp, ManifestEntry));

        BackupInfo? safety = null;
        if (Directory.Exists(targetDir))
        {
            safety = await CreateAsync(targetDir, backupRoot, Loc.T("Geri yükleme öncesi otomatik güvenlik yedeği", "Automatic safety backup before restore"), null, ct);
            // Yeniden üretilebilir klasörler (Binaries vb.) kullanıcı verisi değildir ama silmiyoruz: kenara taşıyoruz.
            var aside = targetDir + $".before-restore-{DateTime.Now:yyyyMMdd_HHmmss}";
            Directory.Move(targetDir, aside);
            try { Directory.Move(temp, targetDir); }
            catch { Directory.Move(aside, targetDir); throw; }
            // Eski klasörü hemen silmiyoruz; kullanıcı kontrol ettikten sonra silebilir.
            return (targetDir, safety);
        }
        Directory.Move(temp, targetDir);
        return (targetDir, safety);
    }
}
