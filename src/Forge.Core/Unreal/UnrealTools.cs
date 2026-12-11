using System.Text.Json;
using System.Text.Json.Nodes;
using Forge.Core.Domain;
using Forge.Core.Processes;

namespace Forge.Core.Unreal;

public sealed record EditorJobResult(bool Success, int ExitCode, JsonObject? Result, IReadOnlyList<string> Log, string? Error);

/// <summary>
/// Unreal Editor otomasyonu: UnrealEditor-Cmd.exe + PythonScriptCommandlet ile proje içindeki betikleri çalıştırır.
/// İş parametreleri FORGE_JOB ortam değişkenindeki JSON dosyasıyla, sonuç FORGE_RESULT dosyasıyla taşınır.
/// Betik sonucu yazmazsa veya "ok": false derse iş başarısız sayılır.
/// </summary>
public static class EditorAutomation
{
    public static async Task<EditorJobResult> RunPythonAsync(
        EngineInstallation engine, string uprojectPath, string scriptPath, JsonObject job,
        Action<string>? onLine = null, CancellationToken ct = default)
    {
        if (!engine.HasEditorCmd) return new(false, -1, null, [], Loc.T($"UnrealEditor-Cmd.exe bulunamadı: {engine.EditorCmdExe}", $"UnrealEditor-Cmd.exe not found: {engine.EditorCmdExe}"));
        if (!File.Exists(scriptPath)) return new(false, -1, null, [], Loc.T($"Betik yok: {scriptPath}", $"Script missing: {scriptPath}"));
        if (EditorLock.IsProjectOpenInEditor(uprojectPath))
            return new(false, -1, null, [], Loc.T("Proje şu anda Unreal Editor'da açık görünüyor. Otomasyon için Editor'u kapatın.", "The project appears to be open in Unreal Editor. Close it first."));

        var work = Path.Combine(Path.GetDirectoryName(uprojectPath)!, "Saved", "Forge", "Jobs", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_") + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(work);
        var jobFile = Path.Combine(work, "job.json");
        var resultFile = Path.Combine(work, "result.json");
        File.WriteAllText(jobFile, job.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        bool nullRhi = !(job["needsRendering"]?.GetValue<bool>() ?? false);
        var args = new RawArguments(string.Join(" ", new[]
        {
            RawArguments.Path(uprojectPath), "-run=pythonscript", RawArguments.KeyValue("-script", scriptPath.Replace('\\', '/')),
            "-unattended", "-nop4", "-nosplash", "-NoSound", "-stdout", "-FullStdOutLogOutput", "-utf8output", nullRhi ? "-NullRHI" : "",
        }.Where(a => a.Length > 0)));
        var env = new Dictionary<string, string> { ["FORGE_JOB"] = jobFile, ["FORGE_RESULT"] = resultFile };
        var pr = await ProcessRunner.RunAsync(engine.EditorCmdExe, args, Path.GetDirectoryName(uprojectPath), onLine, env, ct);
        File.WriteAllLines(Path.Combine(work, "editor.log"), pr.Output);

        if (pr.Cancelled) return new(false, -1, null, pr.Output, Loc.T("İptal edildi.", "Cancelled."));
        if (!File.Exists(resultFile))
            return new(false, pr.ExitCode, null, pr.Output, Loc.T($"Betik sonuç dosyası yazmadı (çıkış kodu {pr.ExitCode}). Python eklentisi etkin mi?", $"Script wrote no result (exit {pr.ExitCode}). Is the Python plugin enabled?"));
        JsonObject? res;
        try { res = JsonNode.Parse(File.ReadAllText(resultFile)) as JsonObject; }
        catch (JsonException ex) { return new(false, pr.ExitCode, null, pr.Output, "result.json: " + ex.Message); }
        bool ok = res?["ok"]?.GetValue<bool>() == true && pr.ExitCode == 0;
        return new(ok, pr.ExitCode, res, pr.Output, ok ? null : res?["error"]?.GetValue<string>() ?? Loc.T($"Editor çıkış kodu {pr.ExitCode}", $"Editor exit code {pr.ExitCode}"));
    }
}

public static class EditorLock
{
    /// <summary>Aynı .uproject için çalışan bir UnrealEditor işlemi var mı? (Komut satırı okunamazsa ad üzerinden yaklaşık kontrol.)</summary>
    public static bool IsProjectOpenInEditor(string uprojectPath)
    {
        try
        {
            var name = Path.GetFileNameWithoutExtension(uprojectPath);
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("UnrealEditor"))
            {
                try { if (p.MainWindowTitle.Contains(name, StringComparison.OrdinalIgnoreCase)) return true; }
                catch (InvalidOperationException) { }
                finally { p.Dispose(); }
            }
        }
        catch (Exception) { }
        return false;
    }
}

/// <summary>C++ proje derlemesi: Engine/Build/BatchFiles/Build.bat ile &lt;Proje&gt;Editor hedefini derler.</summary>
public static class UnrealBuildTool
{
    public static async Task<ProcessResult> BuildEditorTargetAsync(EngineInstallation engine, string uprojectPath, Action<string>? onLine, CancellationToken ct)
    {
        if (!engine.HasBuildBat) throw new FileNotFoundException(Loc.T("Build.bat bulunamadı.", "Build.bat not found."), engine.BuildBat);
        var name = Path.GetFileNameWithoutExtension(uprojectPath);
        return await ProcessRunner.RunBatchAsync(engine.BuildBat,
            [name + "Editor", "Win64", "Development", $"-Project={uprojectPath}", "-WaitMutex", "-FromMsBuild", "-NoHotReloadFromIDE"],
            Path.GetDirectoryName(uprojectPath), onLine, ct);
    }

    public static Task<ProcessResult> GenerateProjectFilesAsync(EngineInstallation engine, string uprojectPath, Action<string>? onLine, CancellationToken ct)
    {
        var bat = Path.Combine(engine.EngineDir, "Build", "BatchFiles", "Build.bat");
        return ProcessRunner.RunBatchAsync(bat, ["-projectfiles", $"-project={uprojectPath}", "-game", "-rocket", "-progress"], Path.GetDirectoryName(uprojectPath), onLine, ct);
    }
}
