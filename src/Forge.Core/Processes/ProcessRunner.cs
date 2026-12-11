using System.Diagnostics;
using System.Text;

namespace Forge.Core.Processes;

public sealed record ProcessResult(int ExitCode, IReadOnlyList<string> Output, TimeSpan Duration, bool Cancelled)
{
    public bool Success => ExitCode == 0 && !Cancelled;
}

/// <summary>Uzun süren dış işlemleri (UAT, UBT, Editor, git) arayüzü dondurmadan çalıştırır.</summary>
/// <summary>
/// Unreal Editor kendi komut satırını ham metinden ayrıştırır (-key="değer" biçimi). Bu tür programlar için
/// argümanlar .NET'in genel tırnaklama kuralıyla değil, burada hazırlanan ham metinle gönderilir.
/// </summary>
public sealed class RawArguments : List<string>
{
    public string Value { get; }
    public RawArguments(string value) { Value = value; Add(value); }

    /// <summary>-key=değer → -key="değer" (değer boşluk içeriyorsa). Çift tırnak içeren değer reddedilir.</summary>
    public static string KeyValue(string key, string value)
    {
        if (value.Contains('"')) throw new ArgumentException("Değer çift tırnak içeremez: " + value);
        return value.Any(char.IsWhiteSpace) ? $"{key}=\"{value}\"" : $"{key}={value}";
    }

    public static string Path(string value)
    {
        if (value.Contains('"')) throw new ArgumentException("Yol çift tırnak içeremez: " + value);
        return "\"" + value + "\"";
    }
}

public static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(
        string fileName, IEnumerable<string> args, string? workingDir = null,
        Action<string>? onLine = null, IDictionary<string, string>? env = null,
        CancellationToken ct = default, int maxKeptLines = 200_000)
    {
        var psi = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = workingDir ?? Environment.CurrentDirectory,
        };
        if (args is RawArguments raw) psi.Arguments = raw.Value;
        else foreach (var a in args) psi.ArgumentList.Add(a);
        if (env is not null) foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;

        var lines = new List<string>();
        var sw = Stopwatch.StartNew();
        using var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        void Handle(string? l)
        {
            if (l is null) return;
            lock (lines) { if (lines.Count < maxKeptLines) lines.Add(l); }
            onLine?.Invoke(l);
        }
        p.OutputDataReceived += (_, e) => Handle(e.Data);
        p.ErrorDataReceived += (_, e) => Handle(e.Data);
        if (!p.Start()) throw new InvalidOperationException($"İşlem başlatılamadı: {fileName}");
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        bool cancelled = false;
        try { await p.WaitForExitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            cancelled = true;
            try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        p.WaitForExit(); // çıkış akışlarının tamamen boşaltılması için
        return new ProcessResult(cancelled ? -1 : p.ExitCode, lines, sw.Elapsed, cancelled);
    }

    /// <summary>
    /// .bat dosyaları CreateProcess ile doğrudan çalıştırılır (Windows cmd'yi kendisi başlatır).
    /// Sondaki ters eğik çizgiler, tırnak kaçışını bozmasın diye kaldırılır.
    /// </summary>
    public static Task<ProcessResult> RunBatchAsync(string batPath, IEnumerable<string> args, string? workingDir = null,
        Action<string>? onLine = null, CancellationToken ct = default)
    {
        var clean = args.Select(a =>
        {
            if (a.Contains('"')) throw new ArgumentException("Argüman çift tırnak içeremez: " + a);
            if (a.IndexOfAny(['&', '|', '<', '>', '^', '%']) >= 0) throw new ArgumentException("Argüman kabuk özel karakteri içeremez: " + a);
            return a.TrimEnd('\\');
        }).ToList();
        return RunAsync(batPath, clean, workingDir, onLine, null, ct);
    }
}
