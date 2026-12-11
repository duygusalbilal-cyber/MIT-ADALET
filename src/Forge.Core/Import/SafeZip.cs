using System.IO.Compression;
using Forge.Core.Domain;

namespace Forge.Core.Import;

public sealed class UnsafeArchiveException(string message) : IOException(message);

public sealed class ZipLimits
{
    public long MaxTotalUncompressed { get; init; } = 64L << 30;  // 64 GB
    public int MaxEntries { get; init; } = 200_000;
    public double MaxCompressionRatio { get; init; } = 200;        // zip bombası koruması
}

/// <summary>
/// Güvenli ZIP açıcı: ZIP Slip (../ veya mutlak yol), sembolik bağlantı, sürücü harfi, ADS (:),
/// yinelenen giriş, aşırı sıkıştırma oranı ve bozuk arşivleri reddeder. Hiçbir şey çalıştırmaz.
/// </summary>
public static class SafeZip
{
    public sealed record Entry(string RelativePath, long Length, long CompressedLength);

    /// <summary>Arşivi açmadan inceler; tehlikeli bir giriş varsa istisna atar.</summary>
    public static List<Entry> Inspect(string zipPath, ZipLimits? limits = null)
    {
        limits ??= new ZipLimits();
        var list = new List<Entry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        ZipArchive archive;
        try { archive = ZipFile.OpenRead(zipPath); }
        catch (InvalidDataException ex) { throw new UnsafeArchiveException(Loc.T($"Bozuk veya geçersiz ZIP: {ex.Message}", $"Corrupt or invalid ZIP: {ex.Message}")); }
        using (archive)
        {
            if (archive.Entries.Count > limits.MaxEntries) throw new UnsafeArchiveException(Loc.T("Arşivde çok fazla dosya var.", "Too many entries."));
            foreach (var e in archive.Entries)
            {
                var rel = ValidateEntryName(e.FullName);
                if (rel is null) continue; // klasör girişi
                // Unix mod bitleri: üst 16 bit. 0xA000 = sembolik bağlantı.
                int unixMode = (e.ExternalAttributes >> 16) & 0xF000;
                if (unixMode == 0xA000) throw new UnsafeArchiveException(Loc.T($"Sembolik bağlantı reddedildi: {e.FullName}", $"Symbolic link rejected: {e.FullName}"));
                if (!seen.Add(rel)) throw new UnsafeArchiveException(Loc.T($"Yinelenen giriş: {e.FullName}", $"Duplicate entry: {e.FullName}"));
                if (e.CompressedLength > 0 && (double)e.Length / e.CompressedLength > limits.MaxCompressionRatio && e.Length > 10 << 20)
                    throw new UnsafeArchiveException(Loc.T($"Şüpheli sıkıştırma oranı (zip bombası?): {e.FullName}", $"Suspicious compression ratio: {e.FullName}"));
                total += e.Length;
                if (total > limits.MaxTotalUncompressed) throw new UnsafeArchiveException(Loc.T("Açılmış boyut sınırı aşıldı.", "Uncompressed size limit exceeded."));
                list.Add(new Entry(rel, e.Length, e.CompressedLength));
            }
        }
        return list;
    }

    /// <summary>Giriş adını doğrular ve normalleştirilmiş göreli yolu döndürür (klasör girişi için null).</summary>
    public static string? ValidateEntryName(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) throw new UnsafeArchiveException("Boş giriş adı.");
        var n = fullName.Replace('\\', '/');
        if (n.EndsWith('/')) return null;
        if (n.StartsWith('/') || (n.Length >= 2 && n[1] == ':') || n.Contains(':'))
            throw new UnsafeArchiveException(Loc.T($"Mutlak yol/sürücü harfi reddedildi: {fullName}", $"Absolute path rejected: {fullName}"));
        var parts = n.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in parts)
        {
            if (p == ".") continue;
            if (p == ".." ) throw new UnsafeArchiveException(Loc.T($"Dizin dışına çıkma (ZIP Slip) reddedildi: {fullName}", $"Path traversal (ZIP Slip) rejected: {fullName}"));
            if (p.IndexOfAny(Path.GetInvalidFileNameChars().Concat(['<', '>', '"', '|', '?', '*']).ToArray()) >= 0 || p.Any(c => c < 32))
                throw new UnsafeArchiveException(Loc.T($"Geçersiz karakter: {fullName}", $"Invalid character: {fullName}"));
            if (p.EndsWith('.') || p.EndsWith(' ')) throw new UnsafeArchiveException(Loc.T($"Geçersiz Windows adı: {fullName}", $"Invalid Windows name: {fullName}"));
        }
        var cleaned = string.Join('/', parts.Where(p => p != "."));
        if (cleaned.Length == 0) return null;
        return cleaned;
    }

    /// <summary>Doğrulanmış arşivi hedefe açar; her dosyanın son yolunun hedef içinde kaldığını ayrıca kontrol eder.</summary>
    public static async Task<List<string>> ExtractAsync(string zipPath, string destDir, IProgress<long>? bytes, CancellationToken ct, ZipLimits? limits = null)
    {
        Inspect(zipPath, limits);
        var root = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        var written = new List<string>();
        using var archive = ZipFile.OpenRead(zipPath);
        var buffer = new byte[1 << 20];
        foreach (var e in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var rel = ValidateEntryName(e.FullName);
            if (rel is null) continue;
            var full = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new UnsafeArchiveException("ZIP Slip: " + e.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            long count = 0;
            try
            {
                await using var src = e.Open();
                await using var dst = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20, true);
                int n;
                while ((n = await src.ReadAsync(buffer, ct)) > 0)
                {
                    count += n;
                    if (count > e.Length) throw new UnsafeArchiveException("Bildirilen boyuttan büyük veri: " + e.FullName);
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                    bytes?.Report(n);
                }
            }
            catch (InvalidDataException)
            {
                throw new UnsafeArchiveException(Loc.T($"Bozuk arşiv verisi (CRC): {e.FullName}", $"Corrupt archive data (CRC): {e.FullName}"));
            }
            written.Add(full);
        }
        return written;
    }
}
