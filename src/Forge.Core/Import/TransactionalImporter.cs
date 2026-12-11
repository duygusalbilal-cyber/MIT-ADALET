using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Forge.Core.Domain;
using Forge.Core.Projects;

namespace Forge.Core.Import;

public enum ItemStatus { Planned, Skipped, Copied, Imported, Failed, RolledBack }

public sealed class ImportItem
{
    public string SourcePath { get; set; } = "";
    public string DisplaySource { get; set; } = "";
    public AssetKind Kind { get; set; }
    public ImportMethod Method { get; set; }
    /// <summary>Proje köküne göre hedef klasör ("Content/Characters/Hero/Meshes"). Kullanıcı değiştirebilir.</summary>
    public string TargetFolder { get; set; } = "";
    public string TargetName { get; set; } = "";
    public long Size { get; set; }
    public string? Sha256 { get; set; }
    public string Reason { get; set; } = "";
    public int Confidence { get; set; }
    public bool Selected { get; set; } = true;
    public bool Conflict { get; set; }
    /// <summary>Hedefte aynı adlı ve SHA-256'sı aynı dosya var: aktarım gereksiz, otomatik atlanır.</summary>
    public bool Identical { get; set; }
    public string? Dependencies { get; set; }
    /// <summary>Animasyonlar için hedef iskelet (/Game/.../SK_X_Skeleton). Boşsa Unreal yeni iskelet oluşturur veya hata verir.</summary>
    public string? Skeleton { get; set; }
    /// <summary>CSV → DataTable için satır yapısı (/Script/Proje.ForgeDialogueLine).</summary>
    public string? RowStruct { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Planned;
    public string? Error { get; set; }

    /// <summary>Kopyalanan dosyalar için hedef dosya; Editor importu için oluşacak .uasset.</summary>
    [JsonIgnore]
    public string TargetRelativeFile => Method == ImportMethod.EditorImport
        ? $"{TargetFolder}/{TargetName}.uasset"
        : $"{TargetFolder}/{TargetName}";

    public string UnrealFolder => "/Game" + (TargetFolder.StartsWith("Content", StringComparison.OrdinalIgnoreCase) ? TargetFolder[7..] : "/" + TargetFolder);
}

public sealed class ImportPlan
{
    public required string TransactionId { get; init; }
    public required string ProjectDir { get; init; }
    public required string ProjectName { get; init; }
    public List<ImportItem> Items { get; } = new();
    public List<string> Warnings { get; } = new();
    public long TotalBytes => Items.Where(i => i.Selected && i.Method != ImportMethod.Unsupported).Sum(i => i.Size);
    public string WorkDir => Path.Combine(ProjectDir, "Saved", "Forge", "Transactions", TransactionId);
}

public enum TxState { Prepared, InProgress, Committed, RolledBack, Failed }

public sealed class TxOp
{
    public string Kind { get; set; } = "";       // "create", "replace", "snapshot-dir"
    public string Target { get; set; } = "";      // proje köküne göre
    public string? Backup { get; set; }           // WorkDir/backup altında
    public bool Done { get; set; }
}

public sealed class TxJournal
{
    public string Id { get; set; } = "";
    public string ProjectDir { get; set; } = "";
    public TxState State { get; set; }
    public DateTime StartedUtc { get; set; }
    public DateTime? FinishedUtc { get; set; }
    public List<TxOp> Ops { get; set; } = new();
    public List<ImportItem> Items { get; set; } = new();
    public string? Error { get; set; }

    internal static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static string PathFor(string workDir) => System.IO.Path.Combine(workDir, "journal.json");
    public void Save(string workDir) => AtomicFile.WriteAllText(PathFor(workDir), JsonSerializer.Serialize(this, Json));
    public static TxJournal? Load(string workDir) => File.Exists(PathFor(workDir)) ? JsonSerializer.Deserialize<TxJournal>(File.ReadAllText(PathFor(workDir)), Json) : null;
}

public sealed record EditorImportRequest(string ProjectDir, JsonObject Job);
public sealed record EditorImportResponse(bool Ok, JsonObject? Result, string? Error);

public sealed class ImportProgress
{
    public long BytesDone { get; set; }
    public long BytesTotal { get; set; }
    public string Phase { get; set; } = "";
    public string? Current { get; set; }
}

/// <summary>
/// Kurumsal kalitede, geri alınabilir dosya aktarımı:
/// incele → doğrula → hedefle → çakışma → disk → SHA-256 → geçici alan → yedek → aktar → Unreal doğrulaması → kesinleştir.
/// Her dosya işleminden ÖNCE günlüğe (write-ahead journal) yazılır; program çökerse açılışta otomatik geri alınır.
/// </summary>
public sealed class TransactionalImporter
{
    public static string TxRoot(string projectDir) => Path.Combine(projectDir, "Saved", "Forge", "Transactions");

    // ---------- 1-5: Plan ----------
    public async Task<ImportPlan> PlanAsync(string projectDir, IEnumerable<string> sources, IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        var state = ForgeProjectState.Load(projectDir);
        var projectName = state?.ProjectName ?? Path.GetFileNameWithoutExtension(Directory.GetFiles(projectDir, "*.uproject").FirstOrDefault() ?? "Project");
        var plan = new ImportPlan { TransactionId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_") + Guid.NewGuid().ToString("N")[..6], ProjectDir = Path.GetFullPath(projectDir), ProjectName = projectName };
        var projectRoot = plan.ProjectDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(plan.WorkDir);

        foreach (var src in sources)
        {
            ct.ThrowIfCancellationRequested();
            var full = Path.GetFullPath(src);
            if (full.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
            {
                plan.Warnings.Add(Loc.T($"Proje içinden aktarım yapılamaz: {src}", $"Cannot import from inside the project: {src}"));
                continue;
            }
            if (Directory.Exists(full))
            {
                var info = new DirectoryInfo(full);
                if (info.LinkTarget is not null) { plan.Warnings.Add(Loc.T($"Sembolik bağlantı klasörü atlandı: {src}", $"Symlinked folder skipped: {src}")); continue; }
                foreach (var f in EnumerateSafe(full, plan.Warnings)) AddFile(plan, f, full);
            }
            else if (File.Exists(full))
            {
                if (full.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    var dest = Path.Combine(plan.WorkDir, "extracted", Path.GetFileNameWithoutExtension(full) + "_" + plan.Items.Count);
                    progress?.Report(new ImportProgress { Phase = Loc.T("ZIP güvenli açılıyor", "Safely extracting ZIP"), Current = full });
                    try
                    {
                        await SafeZip.ExtractAsync(full, dest, null, ct);
                        foreach (var f in EnumerateSafe(dest, plan.Warnings)) AddFile(plan, f, dest, display: Path.GetFileName(full) + "!/" + Path.GetRelativePath(dest, f).Replace('\\', '/'));
                    }
                    catch (UnsafeArchiveException ex)
                    {
                        plan.Warnings.Add($"{Path.GetFileName(full)}: {ex.Message}");
                        try { if (Directory.Exists(dest)) Directory.Delete(dest, true); } catch (IOException) { }
                    }
                }
                else AddFile(plan, full, Path.GetDirectoryName(full));
            }
            else plan.Warnings.Add(Loc.T($"Bulunamadı: {src}", $"Not found: {src}"));
        }

        RecomputeConflicts(plan);

        // Disk alanı: kopya + yedek için 2x pay
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(plan.ProjectDir)!);
            if (drive.AvailableFreeSpace < plan.TotalBytes * 2 + (1L << 30))
                plan.Warnings.Add(Loc.T($"Disk alanı yetersiz olabilir: gereken ~{(plan.TotalBytes * 2 >> 20)} MB, boş {drive.AvailableFreeSpace >> 20} MB", $"Disk space may be insufficient"));
        }
        catch (Exception) { }
        return plan;
    }

    private static IEnumerable<string> EnumerateSafe(string root, List<string> warnings)
    {
        var opts = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System, IgnoreInaccessible = true };
        foreach (var f in Directory.EnumerateFiles(root, "*", opts))
        {
            var fi = new FileInfo(f);
            if (fi.LinkTarget is not null) { warnings.Add(Loc.T($"Sembolik bağlantı atlandı: {f}", $"Symlink skipped: {f}")); continue; }
            yield return f;
        }
    }

    private static void AddFile(ImportPlan plan, string file, string? root, string? display = null)
    {
        var c = AssetClassifier.Classify(file, root);
        var targetFolder = c.TargetFolder.Replace("{{PROJECT}}", plan.ProjectName);
        var name = Path.GetFileName(file);
        if (c.Method == ImportMethod.EditorImport) name = AssetName(c.Kind, Path.GetFileNameWithoutExtension(file));
        if (c.Kind == AssetKind.Plugin || (root is not null && IsInsidePluginFolder(file, root, out _)))
        {
            // Plugin klasörü bütün olarak Plugins/<Ad>/ altına taşınır, yapısı korunur.
            if (IsInsidePluginFolder(file, root!, out var pluginRoot))
            {
                var pname = Path.GetFileName(pluginRoot);
                var rel = Path.GetRelativePath(pluginRoot, file).Replace('\\', '/');
                targetFolder = $"Plugins/{pname}" + (Path.GetDirectoryName(rel) is { Length: > 0 } d ? "/" + d.Replace('\\', '/') : "");
                if (rel.Split('/').Any(p => p is "Binaries" or "Intermediate")) return; // derleme çıktıları alınmaz
                c = c with { Method = c.Method == ImportMethod.Unsupported && c.Kind is AssetKind.Unknown ? ImportMethod.Copy : c.Method == ImportMethod.EditorImport ? ImportMethod.Copy : c.Method,
                    ReasonTr = "Plugin yapısı korunarak proje Plugins klasörüne.", ReasonEn = "Into project Plugins folder, structure preserved." };
                name = Path.GetFileName(file);
                if (Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".dll" or ".bat" or ".cmd" or ".ps1")
                    c = c with { Method = ImportMethod.Unsupported, ReasonTr = "Plugin içindeki ikili/çalıştırılabilir dosyalar alınmaz; plugin kaynaktan derlenir.", ReasonEn = "Binaries inside plugins are not imported; it is built from source." };
            }
        }
        var size = new FileInfo(file).Length;
        plan.Items.Add(new ImportItem
        {
            SourcePath = file, DisplaySource = display ?? file, Kind = c.Kind, Method = c.Method, TargetFolder = targetFolder.TrimEnd('/'),
            TargetName = name, Size = size, Reason = c.Reason, Confidence = c.Confidence, Selected = c.Method != ImportMethod.Unsupported,
            Dependencies = c.Kind == AssetKind.Animation ? Loc.T("İskelet (Skeleton) gerekli", "Requires a Skeleton") : c.Kind == AssetKind.DataTableCsv ? Loc.T("Satır yapısı gerekli", "Requires row struct") : null,
        });
    }

    private static bool IsInsidePluginFolder(string file, string root, out string pluginRoot)
    {
        var dir = Path.GetDirectoryName(file);
        var stop = Path.GetFullPath(root);
        while (dir is not null && dir.Length >= stop.Length)
        {
            if (Directory.EnumerateFiles(dir, "*.uplugin").Any()) { pluginRoot = dir; return true; }
            if (string.Equals(dir, stop, StringComparison.OrdinalIgnoreCase)) break;
            dir = Path.GetDirectoryName(dir);
        }
        pluginRoot = "";
        return false;
    }

    public static string AssetName(AssetKind kind, string baseName)
    {
        var clean = AssetClassifier.Sanitize(baseName);
        var prefix = kind switch
        {
            AssetKind.SkeletalMesh => "SK_", AssetKind.StaticMesh => "SM_", AssetKind.Animation => "A_",
            AssetKind.Texture => "T_", AssetKind.Audio => "S_", AssetKind.DataTableCsv => "DT_", _ => "",
        };
        if (prefix.Length > 0 && clean.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && clean.Length > prefix.Length) clean = clean[prefix.Length..];
        clean = string.Join('_', clean.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(s => char.ToUpperInvariant(s[0]) + s[1..]));
        return prefix + clean;
    }

    /// <summary>Hedef değiştirildiğinde çağrılır: hedefi var olan veya iki kaynağın aynı hedefe yazdığı öğeleri işaretler.</summary>
    public static void RecomputeConflicts(ImportPlan plan)
    {
        var seen = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);
        var root = plan.ProjectDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var i in plan.Items)
        {
            i.Conflict = false;
            if (!i.Selected || i.Method == ImportMethod.Unsupported) continue;
            var full = Path.GetFullPath(Path.Combine(plan.ProjectDir, i.TargetRelativeFile));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) { i.Conflict = true; i.Error = Loc.T("Hedef proje klasörünün dışında.", "Target is outside the project."); continue; }
            if (File.Exists(full))
            {
                // Aynı ad: içerik aynıysa çakışma değil, gereksiz kopya → atla. Farklıysa üzerine yazma uyarısı.
                if (i.Method == ImportMethod.Copy && new FileInfo(full).Length == i.Size && FileHasher.Sha256OfFile(full) == (i.Sha256 ??= FileHasher.Sha256OfFile(i.SourcePath)))
                {
                    i.Identical = true;
                    i.Selected = false;
                    i.Reason = Loc.T("Hedefte aynı içerikli dosya var (SHA-256 eşit): atlandı.", "Identical file already at target (same SHA-256): skipped.");
                    continue;
                }
                i.Conflict = true;
                if (i.Method == ImportMethod.Copy) i.Reason = Loc.T("Hedefte aynı adlı FARKLI içerikli dosya var (SHA-256 farklı). Üzerine yazmak onay ister; eski dosya yedeklenir.", "A DIFFERENT file with the same name exists (SHA-256 differs).");
            }
            if (seen.TryGetValue(i.TargetRelativeFile, out var other)) { i.Conflict = true; other.Conflict = true; }
            else seen[i.TargetRelativeFile] = i;
        }
    }

    // ---------- 6-12: Execute ----------
    public async Task<TxJournal> ExecuteAsync(ImportPlan plan, bool overwriteConflicts,
        Func<EditorImportRequest, CancellationToken, Task<EditorImportResponse>>? editorImport,
        IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        RecomputeConflicts(plan);
        var items = plan.Items.Where(i => i.Selected && i.Method != ImportMethod.Unsupported).ToList();
        if (items.Any(i => i.Error is not null && i.Conflict)) throw new InvalidOperationException(Loc.T("Proje dışına yazan hedef var.", "A target escapes the project."));
        if (!overwriteConflicts && items.Any(i => i.Conflict))
            throw new InvalidOperationException(Loc.T("Çakışan hedefler var. Hedefleri düzeltin veya üzerine yazmayı onaylayın.", "There are conflicting targets."));
        var dup = items.GroupBy(i => i.TargetRelativeFile, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null) throw new InvalidOperationException(Loc.T($"Aynı hedefe iki dosya yazılıyor: {dup.Key}", $"Two files target: {dup.Key}"));
        if (items.Any(i => i.Method == ImportMethod.EditorImport) && editorImport is null)
            throw new InvalidOperationException(Loc.T("Bu aktarım Unreal Editor gerektiriyor ama kullanılabilir Editor yok.", "This import requires Unreal Editor, which is unavailable."));

        var j = new TxJournal { Id = plan.TransactionId, ProjectDir = plan.ProjectDir, State = TxState.InProgress, StartedUtc = DateTime.UtcNow, Items = plan.Items };
        Directory.CreateDirectory(plan.WorkDir);
        j.Save(plan.WorkDir);
        var prog = new ImportProgress { BytesTotal = items.Sum(i => i.Size) * 2 };
        var syncBytes = new SyncProgress(n => { prog.BytesDone += n; progress?.Report(prog); });
        try
        {
            // 6. Kaynak hash'leri (akış tabanlı)
            prog.Phase = Loc.T("SHA-256 hesaplanıyor", "Computing SHA-256");
            foreach (var i in items)
            {
                ct.ThrowIfCancellationRequested();
                prog.Current = i.DisplaySource;
                i.Sha256 = await HashWithProgress(i.SourcePath, syncBytes, ct);
            }

            // 7-9. Kopyalanacaklar: yedekle → .part'a yaz → yerine taşı → hash doğrula
            prog.Phase = Loc.T("Dosyalar aktarılıyor", "Copying files");
            foreach (var i in items.Where(i => i.Method == ImportMethod.Copy))
            {
                ct.ThrowIfCancellationRequested();
                prog.Current = i.TargetRelativeFile;
                var target = Path.Combine(plan.ProjectDir, i.TargetRelativeFile);
                var op = new TxOp { Kind = File.Exists(target) ? "replace" : "create", Target = i.TargetRelativeFile };
                if (op.Kind == "replace")
                {
                    op.Backup = Path.Combine("backup", i.TargetRelativeFile);
                    var bk = Path.Combine(plan.WorkDir, op.Backup);
                    Directory.CreateDirectory(Path.GetDirectoryName(bk)!);
                    File.Copy(target, bk, overwrite: true);
                }
                j.Ops.Add(op); j.Save(plan.WorkDir); // önce niyet
                var h = await FileHasher.CopyWithHashAsync(i.SourcePath, target, syncBytes, ct);
                if (h != i.Sha256) throw new IOException(Loc.T($"Hash uyuşmuyor (kopyalama sırasında kaynak değişti?): {i.TargetRelativeFile}", $"Hash mismatch: {i.TargetRelativeFile}"));
                op.Done = true; i.Status = ItemStatus.Copied; j.Save(plan.WorkDir);
            }

            // 9-10. Editor importu
            var editorItems = items.Where(i => i.Method == ImportMethod.EditorImport).ToList();
            if (editorItems.Count > 0)
            {
                prog.Phase = Loc.T("Unreal Editor içe aktarıyor", "Unreal Editor importing");
                progress?.Report(prog);
                // Hedef klasörlerin anlık görüntüsü: Editor'un oluşturduğu/değiştirdiği her dosya geri alınabilsin.
                foreach (var folder in editorItems.Select(i => i.TargetFolder).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var abs = Path.Combine(plan.ProjectDir, folder);
                    var op = new TxOp { Kind = "snapshot-dir", Target = folder, Backup = Path.Combine("snapshot", folder) };
                    j.Ops.Add(op); j.Save(plan.WorkDir);
                    if (Directory.Exists(abs)) CopyDirectory(abs, Path.Combine(plan.WorkDir, op.Backup));
                    op.Done = true; j.Save(plan.WorkDir);
                }
                // Kaynakları sabit bir yola kopyala (Editor kullanıcı klasörüne erişmeye çalışmasın, kaynak değişmesin).
                var srcDir = Path.Combine(plan.WorkDir, "sources");
                var tasks = new JsonArray();
                int idx = 0;
                foreach (var i in editorItems)
                {
                    var local = Path.Combine(srcDir, $"{idx:D4}_{Path.GetFileName(i.SourcePath)}");
                    var h = await FileHasher.CopyWithHashAsync(i.SourcePath, local, null, ct);
                    if (h != i.Sha256) throw new IOException(Loc.T($"Hash uyuşmuyor: {i.SourcePath}", $"Hash mismatch: {i.SourcePath}"));
                    tasks.Add(new JsonObject
                    {
                        ["id"] = idx, ["filename"] = local.Replace('\\', '/'), ["destination_path"] = i.UnrealFolder,
                        ["destination_name"] = i.TargetName, ["kind"] = i.Kind.ToString(), ["replace"] = overwriteConflicts,
                        ["skeleton"] = i.Skeleton, ["row_struct"] = i.RowStruct,
                    });
                    idx++;
                }
                var job = new JsonObject { ["action"] = "import", ["tasks"] = tasks, ["save"] = true };
                var resp = await editorImport!(new EditorImportRequest(plan.ProjectDir, job), ct);
                if (!resp.Ok) throw new IOException(Loc.T("Unreal Editor içe aktarımı başarısız: ", "Unreal Editor import failed: ") + resp.Error);

                // 10. Unreal kayıt doğrulaması: betiğin bildirdiği VE diskte gerçekten bulunan .uasset
                var results = resp.Result?["tasks"] as JsonArray ?? new JsonArray();
                idx = 0;
                foreach (var i in editorItems)
                {
                    var r = results.FirstOrDefault(x => x?["id"]?.GetValue<int>() == idx);
                    var onDisk = File.Exists(Path.Combine(plan.ProjectDir, i.TargetRelativeFile));
                    if (r?["ok"]?.GetValue<bool>() == true && onDisk) i.Status = ItemStatus.Imported;
                    else { i.Status = ItemStatus.Failed; i.Error = r?["error"]?.GetValue<string>() ?? (onDisk ? null : Loc.T("Beklenen .uasset diskte yok.", "Expected .uasset is missing on disk.")); }
                    idx++;
                }
                if (editorItems.Any(i => i.Status == ItemStatus.Failed))
                    throw new IOException(Loc.T($"{editorItems.Count(i => i.Status == ItemStatus.Failed)} varlık içe aktarılamadı; tüm işlem geri alınıyor.", "Some assets failed; rolling back."));
            }

            // 12. Kesinleştir
            j.State = TxState.Committed;
            j.FinishedUtc = DateTime.UtcNow;
            j.Save(plan.WorkDir);
            TryDelete(Path.Combine(plan.WorkDir, "extracted"));
            TryDelete(Path.Combine(plan.WorkDir, "sources"));
            return j;
        }
        catch (Exception ex)
        {
            j.Error = ex.Message;
            j.Save(plan.WorkDir);
            Rollback(plan.WorkDir);
            var after = TxJournal.Load(plan.WorkDir)!;
            if (ex is OperationCanceledException) throw;
            return after;
        }
    }

    private static async Task<string> HashWithProgress(string path, IProgress<long> p, CancellationToken ct)
    {
        using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan | FileOptions.Asynchronous);
        var buf = new byte[1 << 20];
        int n;
        while ((n = await fs.ReadAsync(buf, ct)) > 0) { sha.AppendData(buf, 0, n); p.Report(n); }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>Günlükteki işlemleri tersten geri alır. Tekrar çalıştırılması güvenlidir (idempotent).</summary>
    public static void Rollback(string workDir)
    {
        var j = TxJournal.Load(workDir) ?? throw new FileNotFoundException("journal.json", workDir);
        if (j.State == TxState.RolledBack) return;
        var errors = new List<string>();
        for (int k = j.Ops.Count - 1; k >= 0; k--)
        {
            var op = j.Ops[k];
            var target = Path.Combine(j.ProjectDir, op.Target);
            try
            {
                switch (op.Kind)
                {
                    case "create":
                        if (File.Exists(target)) File.Delete(target);
                        if (File.Exists(target + ".part")) File.Delete(target + ".part");
                        break;
                    case "replace":
                        var bk = Path.Combine(workDir, op.Backup!);
                        if (File.Exists(bk)) File.Copy(bk, target, overwrite: true);
                        if (File.Exists(target + ".part")) File.Delete(target + ".part");
                        break;
                    case "snapshot-dir":
                        var snap = Path.Combine(workDir, op.Backup!);
                        if (Directory.Exists(target)) Directory.Delete(target, true);
                        if (Directory.Exists(snap)) CopyDirectory(snap, target);
                        break;
                }
            }
            catch (Exception ex) { errors.Add($"{op.Target}: {ex.Message}"); }
        }
        foreach (var i in j.Items.Where(i => i.Status is ItemStatus.Copied or ItemStatus.Imported)) i.Status = ItemStatus.RolledBack;
        j.State = errors.Count == 0 ? TxState.RolledBack : TxState.Failed;
        if (errors.Count > 0) j.Error = (j.Error + "\n" + Loc.T("Geri alma hataları: ", "Rollback errors: ") + string.Join("; ", errors)).Trim();
        j.FinishedUtc = DateTime.UtcNow;
        j.Save(workDir);
    }

    /// <summary>Kesinleşmiş bir aktarımı sonradan geri alır (yedekler duruyorsa).</summary>
    public static void Undo(string projectDir, string txId) => Rollback(Path.Combine(TxRoot(projectDir), txId));

    /// <summary>Program beklenmedik kapanmışsa yarım kalan işlemleri bulur ve geri alır.</summary>
    public static List<string> RecoverInterrupted(string projectDir)
    {
        var recovered = new List<string>();
        var root = TxRoot(projectDir);
        if (!Directory.Exists(root)) return recovered;
        foreach (var dir in Directory.GetDirectories(root))
        {
            TxJournal? j;
            try { j = TxJournal.Load(dir); } catch (JsonException) { continue; }
            if (j?.State is TxState.InProgress or TxState.Prepared)
            {
                j.Error = (j.Error ?? "") + Loc.T(" [Kurtarma: program aktarım sırasında kapanmış]", " [Recovery: app closed during import]");
                j.Save(dir);
                Rollback(dir);
                recovered.Add(j.Id);
            }
        }
        return recovered;
    }

    public static List<TxJournal> History(string projectDir)
    {
        var root = TxRoot(projectDir);
        if (!Directory.Exists(root)) return new();
        return Directory.GetDirectories(root).Select(d => { try { return TxJournal.Load(d); } catch (JsonException) { return null; } })
            .Where(j => j is not null).Select(j => j!).OrderByDescending(j => j.StartedUtc).ToList();
    }

    internal static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var d in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(dst, Path.GetRelativePath(src, d)));
        foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(dst, Path.GetRelativePath(src, f)), overwrite: true);
    }

    private static void TryDelete(string dir) { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    /// <summary>Progress&lt;T&gt; olayları UI iş parçacığına sıraya koyar; bayt sayacı için senkron sürüm.</summary>
    private sealed class SyncProgress(Action<long> a) : IProgress<long> { public void Report(long v) => a(v); }
}
