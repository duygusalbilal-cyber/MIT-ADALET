using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Processes;

namespace Forge.Core.Git;

public sealed record GitChange(string Status, string Path);
public sealed record GitStatus(bool IsRepo, string Branch, string? Upstream, int Ahead, int Behind, List<GitChange> Changes, string? Remote, bool LfsAvailable, bool LfsInstalledInRepo);

/// <summary>
/// git komut satırı üzerinden çalışır. Kimlik doğrulama Git Credential Manager'a bırakılır;
/// uygulama hiçbir jeton saklamaz veya loglamaz. Zorla push (--force) hiçbir yerde kullanılmaz.
/// </summary>
public sealed class GitService(string gitExe)
{
    private async Task<ProcessResult> Git(string dir, CancellationToken ct, params string[] args)
    {
        var env = new Dictionary<string, string> { ["GIT_TERMINAL_PROMPT"] = "0", ["LC_ALL"] = "C" };
        return await ProcessRunner.RunAsync(gitExe, args, dir, null, env, ct);
    }

    public async Task<GitStatus> StatusAsync(string dir, CancellationToken ct = default)
    {
        var inside = await Git(dir, ct, "rev-parse", "--is-inside-work-tree");
        bool lfs = (await Git(dir, ct, "lfs", "version")).Success;
        if (!inside.Success) return new GitStatus(false, "", null, 0, 0, new(), null, lfs, false);
        var st = await Git(dir, ct, "status", "--porcelain=v1", "-b", "-uall");
        string branch = "", upstream = "";
        int ahead = 0, behind = 0;
        var changes = new List<GitChange>();
        foreach (var l in st.Output)
        {
            if (l.StartsWith("## "))
            {
                var h = l[3..];
                var bracket = h.IndexOf(" [", StringComparison.Ordinal);
                var info = bracket >= 0 ? h[(bracket + 2)..].TrimEnd(']') : "";
                var names = bracket >= 0 ? h[..bracket] : h;
                var parts = names.Split("...");
                branch = parts[0].Replace("No commits yet on ", "");
                upstream = parts.Length > 1 ? parts[1] : "";
                foreach (var seg in info.Split(", ", StringSplitOptions.RemoveEmptyEntries))
                {
                    if (seg.StartsWith("ahead ")) int.TryParse(seg[6..], out ahead);
                    if (seg.StartsWith("behind ")) int.TryParse(seg[7..], out behind);
                }
            }
            else if (l.Length > 3) changes.Add(new GitChange(l[..2].Trim(), l[3..].Trim('"')));
        }
        var remote = (await Git(dir, ct, "remote", "get-url", "origin")).Output.FirstOrDefault();
        var attrs = Path.Combine(dir, ".gitattributes");
        bool lfsRepo = File.Exists(attrs) && File.ReadAllText(attrs).Contains("filter=lfs");
        return new GitStatus(true, branch, upstream.Length > 0 ? upstream : null, ahead, behind, changes, remote is null ? null : Redact.Secrets(remote), lfs, lfsRepo);
    }

    public async Task<ProcessResult> InitAsync(string dir, CancellationToken ct = default)
    {
        var r = await Git(dir, ct, "init", "-b", "main");
        if (r.Success && (await Git(dir, ct, "lfs", "version")).Success) await Git(dir, ct, "lfs", "install", "--local");
        return r;
    }

    public Task<ProcessResult> SetRemoteAsync(string dir, string url, CancellationToken ct = default)
    {
        if (!(url.StartsWith("https://github.com/") || url.StartsWith("git@github.com:")))
            throw new ArgumentException(Loc.T("Yalnızca github.com depo adresleri kabul edilir.", "Only github.com repository URLs are accepted."));
        if (url.Contains('@') && url.StartsWith("https://"))
            throw new ArgumentException(Loc.T("Adrese erişim jetonu yazmayın; kimlik doğrulama Git Credential Manager ile yapılır.", "Do not embed tokens in the URL; Git Credential Manager handles auth."));
        return RemoteSet(dir, url, ct);
    }

    private async Task<ProcessResult> RemoteSet(string dir, string url, CancellationToken ct)
    {
        var has = await Git(dir, ct, "remote", "get-url", "origin");
        return has.Success ? await Git(dir, ct, "remote", "set-url", "origin", url) : await Git(dir, ct, "remote", "add", "origin", url);
    }

    public async Task<ProcessResult> CommitAsync(string dir, string message, IEnumerable<string>? paths, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException(Loc.T("Commit mesajı boş olamaz.", "Commit message cannot be empty."));
        var list = paths?.ToList();
        var add = list is { Count: > 0 } ? await Git(dir, ct, ["add", "--", .. list]) : await Git(dir, ct, "add", "-A");
        if (!add.Success) return add;
        return await Git(dir, ct, "commit", "-m", message);
    }

    /// <summary>Normal push. Uzak geçmiş asla zorla değiştirilmez; reddedilirse kullanıcıya pull önerilir.</summary>
    public Task<ProcessResult> PushAsync(string dir, string branch, bool setUpstream, CancellationToken ct = default) =>
        setUpstream ? Git(dir, ct, "push", "-u", "origin", branch) : Git(dir, ct, "push", "origin", branch);

    public Task<ProcessResult> PullAsync(string dir, CancellationToken ct = default) => Git(dir, ct, "pull", "--ff-only");

    public async Task<List<string>> BranchesAsync(string dir, CancellationToken ct = default) =>
        (await Git(dir, ct, "branch", "--format=%(refname:short)")).Output.Where(s => s.Length > 0).ToList();

    public Task<ProcessResult> CheckoutAsync(string dir, string branch, bool create, CancellationToken ct = default) =>
        create ? Git(dir, ct, "switch", "-c", branch) : Git(dir, ct, "switch", branch);

    /// <summary>GitHub CLI varsa Actions çalışmalarını listeler (salt okunur).</summary>
    public static async Task<ProcessResult?> ActionsRunsAsync(string? ghExe, string dir, CancellationToken ct = default) =>
        ghExe is null ? null : await ProcessRunner.RunAsync(ghExe, ["run", "list", "--limit", "10"], dir, null, null, ct);

    public static async Task<ProcessResult?> ReleasesAsync(string? ghExe, string dir, CancellationToken ct = default) =>
        ghExe is null ? null : await ProcessRunner.RunAsync(ghExe, ["release", "list", "--limit", "10"], dir, null, null, ct);
}

public static class PrototypeRestore
{
    /// <summary>
    /// Eski bir commit'teki dosyaları YENİ ve BOŞ bir klasöre çıkarır. Depo geçmişini değiştirmez, push yapmaz,
    /// var olan klasörün üzerine yazmaz. Yalnızca kullanıcı açıkça onayladıktan sonra çağrılmalıdır.
    /// </summary>
    public static async Task<List<string>> RestoreAsync(string gitExe, string repoUrl, string commit, string targetDir, Action<string>? onLine, CancellationToken ct)
    {
        targetDir = Path.GetFullPath(targetDir);
        if (Directory.Exists(targetDir) && Directory.EnumerateFileSystemEntries(targetDir).Any())
            throw new IOException(Loc.T($"Hedef klasör boş değil: {targetDir}. Mevcut dosyaların üzerine yazılmaz.", $"Target folder is not empty: {targetDir}."));
        if (!System.Text.RegularExpressions.Regex.IsMatch(commit, "^[0-9a-f]{7,40}$")) throw new ArgumentException("commit");
        var temp = Path.Combine(Path.GetTempPath(), "forge-restore-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var env = new Dictionary<string, string> { ["GIT_TERMINAL_PROMPT"] = "0" };
            var clone = await ProcessRunner.RunAsync(gitExe, ["clone", "--no-checkout", "--filter=blob:none", repoUrl, temp], null, onLine, env, ct);
            if (!clone.Success) throw new IOException("git clone: " + string.Join("\n", clone.Output.TakeLast(5)));
            var zip = temp + ".zip";
            var arch = await ProcessRunner.RunAsync(gitExe, ["-C", temp, "archive", "--format=zip", "-o", zip, commit], null, onLine, env, ct);
            if (!arch.Success) throw new IOException("git archive: " + string.Join("\n", arch.Output.TakeLast(5)));
            var files = await Import.SafeZip.ExtractAsync(zip, targetDir, null, ct);
            File.Delete(zip);
            return files;
        }
        finally
        {
            try { if (Directory.Exists(temp)) { foreach (var f in Directory.EnumerateFiles(temp, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(temp, true); } }
            catch (Exception) { }
        }
    }
}
