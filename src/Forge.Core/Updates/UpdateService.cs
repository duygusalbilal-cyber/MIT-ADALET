using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Forge.Core.Domain;

namespace Forge.Core.Updates;

public sealed record UpdateInfo(Version Version, string Tag, string SetupUrl, string ShaUrl, string Notes);

/// <summary>
/// GitHub Releases üzerinden güncelleme denetimi. Kurulum dosyası indirildikten sonra aynı sürümün
/// .sha256 dosyasıyla doğrulanır; uyuşmazsa silinir ve çalıştırılmaz.
/// </summary>
public sealed class UpdateService(HttpClient http, string owner = "duygusalbilal-cyber", string repo = "MIT-ADALET")
{
    public const string SetupAsset = "UNREAL-GAME-FORGE-MIT-SETUP.exe";

    public async Task<UpdateInfo?> CheckAsync(Version current, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{owner}/{repo}/releases/latest");
        req.Headers.UserAgent.Add(new ProductInfoHeaderValue("UnrealGameForge", current.ToString()));
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var res = await http.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        return Parse(doc.RootElement, current);
    }

    public static UpdateInfo? Parse(JsonElement release, Version current)
    {
        var tag = release.GetProperty("tag_name").GetString() ?? "";
        var vm = System.Text.RegularExpressions.Regex.Match(tag, @"(\d+\.\d+(\.\d+)?)");   // "v1.2.0" veya "mit-v1.2.0"
        if (!vm.Success || !Version.TryParse(vm.Value, out var v) || v <= current) return null;
        string? setup = null, sha = null;
        foreach (var a in release.GetProperty("assets").EnumerateArray())
        {
            var name = a.GetProperty("name").GetString();
            var url = a.GetProperty("browser_download_url").GetString();
            if (name == SetupAsset) setup = url;
            if (name == SetupAsset + ".sha256") sha = url;
        }
        if (setup is null || sha is null) return null; // doğrulanamayan güncelleme önerilmez
        return new UpdateInfo(v, tag, setup, sha, release.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "");
    }

    public async Task<string> DownloadAndVerifyAsync(UpdateInfo info, string destDir, IProgress<double>? p, CancellationToken ct)
    {
        Directory.CreateDirectory(destDir);
        var shaText = (await http.GetStringAsync(info.ShaUrl, ct)).Trim();
        var expected = shaText.Split(new[] { ' ', '\t', '*' }, StringSplitOptions.RemoveEmptyEntries)[0].ToLowerInvariant();
        if (expected.Length != 64) throw new InvalidDataException(Loc.T("Geçersiz .sha256 dosyası.", "Invalid .sha256 file."));
        var path = Path.Combine(destDir, $"UNREAL-GAME-FORGE-SETUP-{info.Version}.exe");
        using (var res = await http.GetAsync(info.SetupUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            res.EnsureSuccessStatusCode();
            var total = res.Content.Headers.ContentLength ?? 0;
            await using var src = await res.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(path);
            var buf = new byte[1 << 16];
            long done = 0; int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0) { await dst.WriteAsync(buf.AsMemory(0, n), ct); done += n; if (total > 0) p?.Report((double)done / total); }
        }
        string actual;
        await using (var fs = File.OpenRead(path)) actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
        if (actual != expected)
        {
            File.Delete(path);
            throw new InvalidDataException(Loc.T("Güncelleme dosyasının SHA-256 değeri uyuşmuyor; dosya silindi.", "Update SHA-256 mismatch; file deleted."));
        }
        return path;
    }
}
