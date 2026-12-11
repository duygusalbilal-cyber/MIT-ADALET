using System.Diagnostics;
using System.Text.Json.Nodes;
using Forge.Core.Build;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Processes;
using Forge.Core.Templates;
using Forge.Core.Unreal;

namespace Forge.Core.Projects;

public sealed record StepReport(string Name, StepStatus Status, string Detail);

/// <summary>
/// Arayüzden bağımsız iş akışları. Her adımın gerçek sonucu raporlanır; bir adım çalıştırılamadıysa
/// (motor yok, Visual Studio yok) "Kontrol edilmedi/Hata" olarak döner, başarılı gösterilmez.
/// </summary>
public sealed class ForgeWorkflow(TemplateLibrary library, OperationLog log)
{
    public TemplateLibrary Library => library;

    private string Script(string projectDir, string name)
    {
        var inProject = Path.Combine(projectDir, "Scripts", "Forge", name);
        if (File.Exists(inProject)) return inProject;
        // Forge dışı projeler: betiği projeye kopyala (Editor proje içindeki betiği çalıştırır)
        var src = Path.Combine(library.EditorScriptsDir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(inProject)!);
        File.Copy(src, inProject, overwrite: true);
        return inProject;
    }

    /// <summary>Forge dışı projelerde (ör. eski prototip) adım durumlarını saklamak için forge.project.json oluşturur. Başka dosyaya dokunmaz.</summary>
    public static ForgeProjectState LoadOrCreateState(string projectDir)
    {
        var st = ForgeProjectState.Load(projectDir);
        if (st is not null) return st;
        var up = UProject(projectDir);
        string assoc = "";
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(up));
            assoc = doc.RootElement.TryGetProperty("EngineAssociation", out var a) ? a.GetString() ?? "" : "";
        }
        catch (System.Text.Json.JsonException) { }
        st = new ForgeProjectState { ProjectName = Path.GetFileNameWithoutExtension(up), CreatedUtc = DateTime.UtcNow, EngineAssociation = assoc, ForgeVersion = ProjectGenerator.ForgeVersion };
        st.Manifest.DisplayName = st.ProjectName;
        st.Save(projectDir);
        return st;
    }

    public static string UProject(string projectDir) =>
        Directory.GetFiles(projectDir, "*.uproject").SingleOrDefault() ?? throw new FileNotFoundException(Loc.T("Projede tek bir .uproject bulunmalı.", "Project must contain exactly one .uproject."));

    public async Task<StepReport> BuildCppAsync(string projectDir, EngineInstallation engine, Action<string>? onLine, CancellationToken ct)
    {
        var up = UProject(projectDir);
        var op = log.Start(Loc.T("C++ Editor derlemesi", "C++ editor build"), Path.GetFileNameWithoutExtension(up), projectDir);
        var state = LoadOrCreateState(projectDir);
        try
        {
            if (!Directory.Exists(Path.Combine(projectDir, "Source")))
            {
                log.Finish(op, OperationResult.Success);
                return new(op.Name, StepStatus.Ready, Loc.T("Projede C++ kaynağı yok; derleme gerekmiyor.", "No C++ source; nothing to build."));
            }
            var r = await UnrealBuildTool.BuildEditorTargetAsync(engine, up, l => { log.Line(op, l); onLine?.Invoke(l); }, ct);
            var ok = r.Success;
            if (state is not null) { state.CppBuild = ok ? StepStatus.Ready : StepStatus.Error; state.LastBuildUtc = DateTime.UtcNow; state.LastError = ok ? null : op.Name; state.Save(projectDir); }
            op.ErrorCodes.Add($"ExitCode={r.ExitCode}");
            log.Finish(op, r.Cancelled ? OperationResult.Cancelled : ok ? OperationResult.Success : OperationResult.Failed, ok ? null : Loc.T($"Build.bat çıkış kodu {r.ExitCode}", $"Build.bat exit code {r.ExitCode}"));
            return new(op.Name, ok ? StepStatus.Ready : StepStatus.Error, ok ? Loc.T($"Derleme başarılı ({r.Duration:mm\\:ss})", $"Build succeeded ({r.Duration:mm\\:ss})") : string.Join("\n", op.Suggestions.DefaultIfEmpty(Loc.T("Logu inceleyin.", "See the log."))));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Finish(op, OperationResult.Failed, ex.Message);
            return new(op.Name, StepStatus.Error, ex.Message);
        }
    }

    public async Task<StepReport> CreateMapAsync(string projectDir, EngineInstallation engine, string layoutId, string mapName, bool makeDefault, Action<string>? onLine, CancellationToken ct)
    {
        var layout = GameCatalog.FindMap(layoutId) ?? throw new ArgumentException(layoutId);
        if (layout.Support == SupportLevel.NotImplemented) return new(layout.Name, StepStatus.Error, layout.Note);
        var up = UProject(projectDir);
        var state = LoadOrCreateState(projectDir);
        var project = Path.GetFileNameWithoutExtension(up);
        var op = log.Start(Loc.T("Harita oluşturma: ", "Create map: ") + layout.Name, project, projectDir);
        var mods = state?.InstalledModules ?? new();
        var job = new JsonObject
        {
            ["action"] = "create_map",
            ["layout"] = layoutId,
            ["map_path"] = "/Game/Maps/" + AssetClassifier.Sanitize(mapName),
            ["world_partition"] = layout.WorldPartition,
            ["project"] = project,
            ["spawn_npc"] = mods.Contains("npc"),
            ["spawn_pickups"] = mods.Contains("interaction") && mods.Contains("inventory"),
            ["overwrite"] = false,
        };
        var r = await EditorAutomation.RunPythonAsync(engine, up, Script(projectDir, "forge_create_map.py"), job, l => { log.Line(op, l); onLine?.Invoke(l); }, ct);
        var mapFile = Path.Combine(projectDir, "Content", "Maps", AssetClassifier.Sanitize(mapName) + ".umap");
        bool ok = r.Success && File.Exists(mapFile) && (r.Result?["load_test"]?.GetValue<bool>() ?? false);
        if (ok && makeDefault) SetDefaultMap(projectDir, "/Game/Maps/" + AssetClassifier.Sanitize(mapName));
        if (state is not null)
        {
            state.MapCreated = ok ? StepStatus.Ready : StepStatus.Error;
            if (ok && !state.Maps.Contains(mapName)) state.Maps.Add(mapName);
            state.Save(projectDir);
        }
        log.Finish(op, ok ? OperationResult.Success : OperationResult.Failed, ok ? null : r.Error ?? Loc.T("Harita dosyası oluşmadı veya yükleme testi geçmedi.", "Map file missing or load test failed."));
        return new(op.Name, ok ? StepStatus.Ready : StepStatus.Error, ok ? Loc.T($"{mapFile} oluşturuldu ve yeniden yüklenerek doğrulandı.", $"{mapFile} created and verified by reloading.") : (r.Error ?? Loc.T("Harita doğrulanamadı.", "Map could not be verified.")));
    }

    public static void SetDefaultMap(string projectDir, string packagePath)
    {
        var ini = Path.Combine(projectDir, "Config", "DefaultEngine.ini");
        var name = packagePath.Split('/').Last();
        var full = $"{packagePath}.{name}";
        var lines = File.Exists(ini) ? File.ReadAllLines(ini).ToList() : new List<string>();
        int sec = lines.FindIndex(l => l.Trim() == "[/Script/EngineSettings.GameMapsSettings]");
        if (sec < 0) { lines.Insert(0, ""); lines.Insert(0, "[/Script/EngineSettings.GameMapsSettings]"); sec = 0; }
        foreach (var key in new[] { "GameDefaultMap", "EditorStartupMap" })
        {
            int end = lines.FindIndex(sec + 1, l => l.StartsWith('['));
            if (end < 0) end = lines.Count;
            int idx = lines.FindIndex(sec + 1, end - sec - 1, l => l.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) lines[idx] = $"{key}={full}"; else lines.Insert(sec + 1, $"{key}={full}");
        }
        AtomicFile.WriteAllText(ini, string.Join("\r\n", lines) + "\r\n");

        var game = Path.Combine(projectDir, "Config", "DefaultGame.ini");
        if (File.Exists(game))
        {
            var text = File.ReadAllText(game);
            var entry = $"+MapsToCook=(FilePath=\"{packagePath}\")";
            if (!text.Contains(entry))
            {
                text = text.Contains("[/Script/UnrealEd.ProjectPackagingSettings]")
                    ? text.Replace("[/Script/UnrealEd.ProjectPackagingSettings]", "[/Script/UnrealEd.ProjectPackagingSettings]\r\n" + entry)
                    : text + "\r\n[/Script/UnrealEd.ProjectPackagingSettings]\r\n" + entry + "\r\n";
                AtomicFile.WriteAllText(game, text);
            }
        }
    }

    public async Task<(StepReport Report, JsonObject? Result)> ValidateInEditorAsync(string projectDir, EngineInstallation engine, Action<string>? onLine, CancellationToken ct)
    {
        var up = UProject(projectDir);
        var op = log.Start(Loc.T("Editor doğrulaması", "Editor validation"), Path.GetFileNameWithoutExtension(up), projectDir);
        var r = await EditorAutomation.RunPythonAsync(engine, up, Script(projectDir, "forge_validate.py"), new JsonObject { ["action"] = "validate" },
            l => { log.Line(op, l); onLine?.Invoke(l); }, ct);
        var state = LoadOrCreateState(projectDir);
        int errors = r.Result?["errors"]?.AsArray().Count ?? -1;
        var status = !r.Success && r.Result is null ? StepStatus.Error : errors == 0 ? StepStatus.Ready : StepStatus.Error;
        if (state is not null) { state.EditorValidation = status; state.Save(projectDir); }
        log.Finish(op, status == StepStatus.Ready ? OperationResult.Success : OperationResult.Failed, r.Error);
        return (new(op.Name, status, r.Error ?? Loc.T($"{errors} sorun bulundu.", $"{errors} problems found.")), r.Result);
    }

    public Func<EditorImportRequest, CancellationToken, Task<EditorImportResponse>> EditorImporter(EngineInstallation engine, Action<string>? onLine) =>
        async (req, ct) =>
        {
            var up = UProject(req.ProjectDir);
            var r = await EditorAutomation.RunPythonAsync(engine, up, Script(req.ProjectDir, "forge_import.py"), req.Job, onLine, ct);
            return new EditorImportResponse(r.Success, r.Result, r.Error);
        };

    public sealed record PackageReport(StepStatus Status, PackageStage LastStage, string Detail, PackageVerifier.Result? Verification, bool? LaunchTest, string? ExitCode);

    public async Task<PackageReport> PackageAsync(PackageOptions o, EngineInstallation engine, Action<PackageStage>? onStage, Action<string>? onLine, CancellationToken ct)
    {
        var projectDir = Path.GetDirectoryName(o.UProjectPath)!;
        var name = Path.GetFileNameWithoutExtension(o.UProjectPath);
        var op = log.Start(Loc.T("Windows paketleme", "Windows packaging") + $" ({o.Config})", name, o.OutputDir);
        if (!engine.HasUat) { log.Finish(op, OperationResult.Failed, "RunUAT.bat"); return new(StepStatus.Error, PackageStage.NotStarted, Loc.T("RunUAT.bat bulunamadı: paketleme yapılamaz.", "RunUAT.bat not found: cannot package."), null, null, null); }
        var stage = PackageStage.NotStarted;
        string? exit = null;
        var r = await ProcessRunner.RunBatchAsync(engine.RunUatBat, BuildCookRun.Arguments(o), projectDir, l =>
        {
            log.Line(op, l);
            onLine?.Invoke(l);
            if (BuildCookRun.DetectStage(l) is { } s && s != stage) { stage = s; onStage?.Invoke(s); }
            if (BuildCookRun.ParseExitCode(l) is { } ec) exit = $"{ec.Code} {ec.Name}".Trim();
        }, ct);
        if (exit is not null) op.ErrorCodes.Add("UAT ExitCode=" + exit);
        op.ErrorCodes.Add($"ProcessExit={r.ExitCode}");
        var state = LoadOrCreateState(projectDir);
        if (!r.Success)
        {
            if (state is not null) { state.Package = StepStatus.Error; state.LastError = "UAT " + (exit ?? r.ExitCode.ToString()); state.Save(projectDir); }
            log.Finish(op, r.Cancelled ? OperationResult.Cancelled : OperationResult.Failed, Loc.T($"UAT başarısız (aşama: {stage}, kod: {exit ?? r.ExitCode.ToString()})", $"UAT failed (stage {stage}, code {exit ?? r.ExitCode.ToString()})"));
            onStage?.Invoke(PackageStage.Failed);
            return new(StepStatus.Error, stage, op.Error!, null, null, exit);
        }
        var v = PackageVerifier.Verify(o.OutputDir, name, o.Pak);
        bool? launch = null;
        if (v.Ok && v.ExePath is not null) launch = await LaunchTestAsync(v.ExePath, op, ct);
        var ok = v.Ok && launch == true;
        if (state is not null) { state.Package = ok ? StepStatus.Ready : StepStatus.Warning; state.LastPackageUtc = DateTime.UtcNow; state.LastPackageDir = o.OutputDir; state.Save(projectDir); }
        log.Finish(op, ok ? OperationResult.Success : OperationResult.Failed, ok ? null : Loc.T("Paket doğrulaması veya başlangıç testi geçmedi.", "Package verification or launch test failed."));
        onStage?.Invoke(ok ? PackageStage.Done : PackageStage.Failed);
        return new(ok ? StepStatus.Ready : StepStatus.Warning, PackageStage.Done, v.ExePath ?? "", v, launch, exit);
    }

    /// <summary>
    /// Başlangıç testi: paket -nullrhi ile başlatılır; 25 sn içinde çökmezse (çalışıyorsa veya 0 ile çıktıysa) geçer.
    /// Bu oynanışı doğrulamaz; yalnızca oyunun açılıp hemen çökmediğini gösterir.
    /// </summary>
    public async Task<bool> LaunchTestAsync(string exe, OperationRecord op, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)! };
        foreach (var a in new[] { "-nullrhi", "-unattended", "-nosound", "-log", "-windowed", "-ResX=640", "-ResY=360" }) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        if (p is null) return false;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            await p.WaitForExitAsync(timeout.Token);
            log.Line(op, $"Launch test: process exited with {p.ExitCode}");
            return p.ExitCode == 0;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            log.Line(op, "Launch test: still running after 25 s → OK");
            return true;
        }
        finally
        {
            try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
    }
}
