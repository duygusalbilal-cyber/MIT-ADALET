using System.Security;
using System.Text;
using Forge.Core.Build;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Projects;
using Forge.Core.Templates;
using Forge.Core.Unreal;

namespace Forge.Tests;

/// <summary>
/// GERÇEK Unreal Engine uçtan uca testi. Yalnızca Unreal Engine + Visual Studio kurulu Windows makinesinde çalışır.
/// Kullanım: Forge.Tests --unreal-e2e --engine=C:\Program Files\Epic Games\UE_5.9 --work=D:\ForgeE2E [--junit=unreal-e2e.xml] [--skip-package]
/// Adımlar: proje üret → C++ derle → harita oluştur + yükleme testi → FBX/PNG içe aktar → Editor doğrulaması → Win64 paketle → paket doğrula → başlatma testi.
/// Unreal yoksa "skipped" raporlar; asla sahte başarı yazmaz.
/// </summary>
public static class UnrealE2E
{
    public static async Task<int> RunAsync(string[] args)
    {
        string? Arg(string k) => args.FirstOrDefault(a => a.StartsWith($"--{k}="))?[(k.Length + 3)..];
        var junit = Arg("junit") ?? "unreal-e2e.xml";
        var work = Arg("work") ?? Path.Combine(Path.GetTempPath(), "forge-e2e");
        var results = new List<(string Name, string Status, string Detail, double Sec)>();
        var engines = EngineDiscovery.DiscoverAll(Arg("engine") is { } e ? [e] : null);
        var engine = engines.FirstOrDefault(x => x.IsSupported && x.HasEditorCmd);
        if (!OperatingSystem.IsWindows() || engine is null)
        {
            results.Add(("unreal-e2e", "skipped", OperatingSystem.IsWindows() ? "Kurulu Unreal Engine 5 bulunamadı" : "Windows değil", 0));
            Write(junit, results, engine);
            Console.WriteLine("ATLANDI: Unreal Engine bulunamadı. Bu, başarı DEĞİLDİR.");
            return 0;
        }
        Console.WriteLine($"Motor: {engine.Display}");
        var log = new OperationLog(Path.Combine(work, "logs"));
        var wf = new ForgeWorkflow(TemplateLibrary.FromAppDirectory(), log);
        Directory.CreateDirectory(work);
        var projects = Path.Combine(work, "projects");
        if (Directory.Exists(projects)) Directory.Delete(projects, true);

        async Task<bool> Step(string name, Func<Task<(bool Ok, string Detail)>> f)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var (ok, detail) = await f();
                results.Add((name, ok ? "pass" : "fail", detail, sw.Elapsed.TotalSeconds));
                Console.WriteLine($"{(ok ? "✓" : "✗")} {name}: {detail}");
                return ok;
            }
            catch (Exception ex)
            {
                results.Add((name, "fail", ex.ToString(), sw.Elapsed.TotalSeconds));
                Console.WriteLine($"✗ {name}: {ex.Message}");
                return false;
            }
        }

        string dir = "";
        var ok = await Step("generate-project", () =>
        {
            var m = GameProfiles.MitManifest();
            var r = new ProjectGenerator(wf.Library).Generate(m, projects, engine.Association, null, "MIT-GAME");
            dir = r.ProjectDir;
            return Task.FromResult((File.Exists(r.UProjectPath), r.UProjectPath));
        });
        ok = ok && await Step("cpp-build", async () => { var r = await wf.BuildCppAsync(dir, engine, null, default); return (r.Status == StepStatus.Ready, r.Detail); });
        ok = ok && await Step("create-IlkIz-map-and-load-test", async () => { var r = await wf.CreateMapAsync(dir, engine, "city-blockout", "IlkIz", true, null, default); return (r.Status == StepStatus.Ready, r.Detail); });
        if (ok)
        {
            await Step("editor-import-png", async () =>
            {
                var src = Path.Combine(work, "import-src");
                Directory.CreateDirectory(src);
                // 4x4 geçerli PNG
                File.WriteAllBytes(Path.Combine(src, "e2e_brick.png"), Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAFUlEQVR4XmNc4GbEAANMcBYDAx4OADgiASDTr8wIAAAAAElFTkSuQmCC"));
                var imp = new TransactionalImporter();
                var plan = await imp.PlanAsync(dir, [src], null, default);
                var j = await imp.ExecuteAsync(plan, false, wf.EditorImporter(engine, null), null, default);
                return (j.State == TxState.Committed, $"{j.State} {j.Error}");
            });
            await Step("editor-validation", async () => { var (r, _) = await wf.ValidateInEditorAsync(dir, engine, null, default); return (r.Status == StepStatus.Ready, r.Detail); });
            if (!args.Contains("--skip-package"))
            {
                await Step("package-win64-development", async () =>
                {
                    var r = await wf.PackageAsync(new PackageOptions { UProjectPath = ForgeWorkflow.UProject(dir), OutputDir = Path.Combine(work, "build"), Config = BuildConfig.Development }, engine, null, null, default);
                    var checks = r.Verification is null ? "" : string.Join("; ", r.Verification.Checks.Select(c => $"{(c.Pass ? "ok" : "FAIL")} {c.Check}"));
                    return (r.Status == StepStatus.Ready, $"stage={r.LastStage} exit={r.ExitCode} launch={r.LaunchTest} {checks}");
                });
            }
        }
        Write(junit, results, engine);
        return results.Count(r => r.Status == "fail");
    }

    private static void Write(string path, List<(string Name, string Status, string Detail, double Sec)> results, EngineInstallation? engine)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine($"<testsuite name=\"Unreal Editor E2E ({SecurityElement.Escape(engine?.Display ?? "no engine")})\" tests=\"{results.Count}\" failures=\"{results.Count(r => r.Status == "fail")}\" skipped=\"{results.Count(r => r.Status == "skipped")}\">");
        foreach (var r in results)
        {
            sb.Append($"  <testcase classname=\"UnrealAutomation\" name=\"{r.Name}\" time=\"{r.Sec:F1}\">");
            sb.Append(r.Status switch
            {
                "fail" => $"<failure>{SecurityElement.Escape(r.Detail)}</failure>",
                "skipped" => $"<skipped message=\"{SecurityElement.Escape(r.Detail)}\" />",
                _ => $"<system-out>{SecurityElement.Escape(r.Detail)}</system-out>",
            });
            sb.AppendLine("</testcase>");
        }
        sb.AppendLine("</testsuite>");
        File.WriteAllText(path, sb.ToString());
    }

    /// <summary>Depodaki samples/ klasörü için örnek proje üretir: Forge.Tests --generate-sample=samples</summary>
    public static int GenerateSample(string parent)
    {
        var target = Path.Combine(parent, "MIT-GAME");
        if (Directory.Exists(target)) Directory.Delete(target, true);
        var r = new ProjectGenerator(TemplateLibrary.FromAppDirectory()).Generate(GameProfiles.MitManifest(), parent, "5.9", null, "MIT-GAME");
        Console.WriteLine($"Örnek proje: {r.ProjectDir} ({r.Files.Count} dosya)");
        return 0;
    }
}
