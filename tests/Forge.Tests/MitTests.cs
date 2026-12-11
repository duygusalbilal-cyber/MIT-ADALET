using System.Text.Json;
using Forge.Core.Domain;
using Forge.Core.Git;
using Forge.Core.Health;
using Forge.Core.Import;
using Forge.Core.Projects;
using Forge.Core.Templates;
using Forge.Core.Unreal;

namespace Forge.Tests;

public static class MitTests
{
    private static GenerationResult GenerateMit(string parent) =>
        new ProjectGenerator(TemplateLibrary.FromAppDirectory()).Generate(GameProfiles.MitManifest(), parent, "5.9");

    [Test]
    public static void MitProfileIsDefaultAndValid()
    {
        var p = GameProfiles.Find(GameProfiles.MitId)!;
        Assert.Equal("MİT — GÖLGE HATTI", p.TitleTr);
        Assert.Equal(0, p.Manifest.Validate().Count);
        Assert.Equal(6, p.Manifest.Characters.Count);
        Assert.True(p.Manifest.Characters.Contains("Mert Karahan"));
        Assert.Equal("IlkIz", p.Manifest.DefaultMapName);
        Assert.Equal("İstanbul — İlk İz", p.Manifest.Episode);
        Assert.Equal(16, p.Mechanics.Count);
        Assert.Equal(p.Manifest.ToJson(), GameManifest.FromJson(p.Manifest.ToJson()).ToJson());
    }

    [Test]
    public static void MitProjectUsesMitNameAndIlkIzMap()
    {
        var r = GenerateMit(TempDir.Create());
        Assert.Equal("MIT", r.ProjectName);
        var ini = File.ReadAllText(Path.Combine(r.ProjectDir, "Config", "DefaultEngine.ini"));
        Assert.Contains("GameDefaultMap=/Game/Maps/IlkIz.IlkIz", ini);
        Assert.Contains("+MapsToCook=(FilePath=\"/Game/Maps/IlkIz\")", File.ReadAllText(Path.Combine(r.ProjectDir, "Config", "DefaultGame.ini")));
        foreach (var f in new[] { "ForgeEvidenceSubsystem.h", "ForgePhoneComponent.h", "ForgeVehiclePawn.h", "ForgeNPCCharacter.h" })
            Assert.True(File.Exists(Path.Combine(r.ProjectDir, "Source", "MIT", "Public", f)), f);
        var character = File.ReadAllText(Path.Combine(r.ProjectDir, "Source", "MIT", "Private", "MITCharacter.cpp"));
        Assert.Contains("Phone->TogglePhone()", character);
        var save = File.ReadAllText(Path.Combine(r.ProjectDir, "Source", "MIT", "Public", "MITSaveGame.h"));
        Assert.Contains("TArray<FForgeEvidence> Evidence;", save);
        var pickup = File.ReadAllText(Path.Combine(r.ProjectDir, "Source", "MIT", "Private", "ForgePickupActor.cpp"));
        Assert.Contains("AddEvidence(EvidenceId", pickup);
        var plan = File.ReadAllText(Path.Combine(r.ProjectDir, "Docs", "ProjectPlan.md"));
        Assert.Contains("Mert Karahan: model EKSİK", plan);
        Assert.Contains("Çay ocakları: EKSİK", plan);
        Assert.Contains("\"ChaosVehicles\"", File.ReadAllText(Path.Combine(r.ProjectDir, "Source", "MIT", "MIT.Build.cs")));
    }

    [Test]
    public static void ScannerReportsMissingFolder()
    {
        var p = GameProfiles.Find(GameProfiles.MitId)!;
        var res = ProfileScanner.Scan(Path.Combine(TempDir.Create(), "MIT-GAME"), p, []);
        Assert.Equal(1, res.Count);
        Assert.Equal(FeatureStatus.Missing, res[0].Status);
    }

    [Test]
    public static void ScannerNeverCallsUnbuiltCodeInstalled()
    {
        var r = GenerateMit(TempDir.Create());
        var p = GameProfiles.Find(GameProfiles.MitId)!;
        var engines = EngineDiscovery.DiscoverAll([EngineTests.FakeEngine(TempDir.Create())]);
        var res = ProfileScanner.Scan(r.ProjectDir, p, engines);
        FeatureScan Get(string area) => res.First(x => x.Area == area);
        Assert.Equal(FeatureStatus.Installed, Get(".uproject").Status);
        Assert.Equal(FeatureStatus.Installed, Get("Motor sürümü").Status);
        Assert.Equal(FeatureStatus.NotTested, Get("Oyun modu").Status);
        Assert.Equal(FeatureStatus.NotTested, Get("Delil sistemi").Status);
        Assert.Equal(FeatureStatus.Missing, Get("IlkIz haritası").Status);
        Assert.Equal(FeatureStatus.Missing, Get("Grafik ayarları").Status);
        Assert.Equal(FeatureStatus.Missing, Get("Karakter: Mert Karahan").Status);
        Assert.False(res.Any(x => x.Status == FeatureStatus.Installed && x.Area.Contains("sistemi")), "derlenmemiş sistem Kurulu sayılmamalı");

        // Derleme başarılı işaretlenince kod özellikleri "Kurulu"; hatalıysa "Hatalı"
        var st = ForgeProjectState.Load(r.ProjectDir)!;
        st.CppBuild = StepStatus.Ready; st.Save(r.ProjectDir);
        Assert.Equal(FeatureStatus.Installed, ProfileScanner.Scan(r.ProjectDir, p, engines).First(x => x.Area == "Görev sistemi").Status);
        st.CppBuild = StepStatus.Error; st.Save(r.ProjectDir);
        Assert.Equal(FeatureStatus.Broken, ProfileScanner.Scan(r.ProjectDir, p, engines).First(x => x.Area == "Görev sistemi").Status);

        // Yanlış motor sürümü → Uyumsuz
        var e58 = EngineDiscovery.DiscoverAll([EngineTests.FakeEngine(TempDir.Create(), """{"MajorVersion":5,"MinorVersion":8,"PatchVersion":0}""")]);
        var up = Path.Combine(r.ProjectDir, "MIT.uproject");
        File.WriteAllText(up, File.ReadAllText(up).Replace("\"5.9\"", "\"5.8\""));
        Assert.Equal(FeatureStatus.Incompatible, ProfileScanner.Scan(r.ProjectDir, p, e58).First(x => x.Area == "Motor sürümü").Status);
    }

    [Test]
    public static void ScannerDetectsLegacyPrototypeStyleProject()
    {
        // Eski prototipe benzer, Forge dışı proje: tek dosyada sınıflar, IlkIz haritası
        var dir = TempDir.Create();
        File.WriteAllText(Path.Combine(dir, "MIT.uproject"), """{"FileVersion":3,"EngineAssociation":"5.9","Modules":[{"Name":"MIT","Type":"Runtime"}]}""");
        Directory.CreateDirectory(Path.Combine(dir, "Source", "MIT"));
        File.WriteAllText(Path.Combine(dir, "Source", "MIT", "MitGame.h"), "class AMitCharacter : public ACharacter {}; class AMitMode : public AGameModeBase {}; class UMitSave : public USaveGame {}; void Phone(); void Interact();");
        Directory.CreateDirectory(Path.Combine(dir, "Content", "Maps"));
        File.WriteAllBytes(Path.Combine(dir, "Content", "Maps", "IlkIz.umap"), ImportTests.FakeUAsset());
        var res = ProfileScanner.Scan(dir, GameProfiles.Find(GameProfiles.MitId)!, []);
        Assert.Equal(FeatureStatus.NotTested, res.First(x => x.Area == "IlkIz haritası").Status);
        Assert.Equal(FeatureStatus.NotTested, res.First(x => x.Area == "Ana karakter").Status);
        Assert.Equal(FeatureStatus.Missing, res.First(x => x.Area == "Player Controller").Status);
        Assert.Equal(FeatureStatus.NotTested, res.First(x => x.Area == "Telefon sistemi").Status);
        Assert.Equal(FeatureStatus.Missing, res.First(x => x.Area == "Motor sürümü").Status);
        // forge.project.json yokken durum dosyası istenirse oluşturulur, başka dosyaya dokunulmaz
        var st = ForgeWorkflow.LoadOrCreateState(dir);
        Assert.Equal("MIT", st.ProjectName);
        Assert.Equal("5.9", st.EngineAssociation);
    }

    [Test]
    public static void HealthFixesAreBackedUpAndWork()
    {
        var r = GenerateMit(TempDir.Create());
        var engines = EngineDiscovery.DiscoverAll([EngineTests.FakeEngine(TempDir.Create(), """{"MajorVersion":5,"MinorVersion":9,"PatchVersion":0}""")]);
        // Başka bir harita var, IlkIz yok → güvenli düzeltme önerilmeli
        Directory.CreateDirectory(Path.Combine(r.ProjectDir, "Content", "Maps"));
        File.WriteAllBytes(Path.Combine(r.ProjectDir, "Content", "Maps", "Test.umap"), ImportTests.FakeUAsset());
        var map = HealthChecker.RunStatic(r.ProjectDir, engines).First(i => i.Area == "Varsayılan harita");
        Assert.Equal("set-default-map:/Game/Maps/Test", map.FixId);
        Assert.False(map.FixRisky);
        HealthFixes.Apply(r.ProjectDir, map.FixId!);
        Assert.Equal(CheckState.Ready, HealthChecker.RunStatic(r.ProjectDir, engines).First(i => i.Area == "Varsayılan harita").State);
        Assert.True(Directory.GetFiles(Path.Combine(r.ProjectDir, "Saved", "Forge", "FixBackups"), "DefaultEngine.ini", SearchOption.AllDirectories).Length == 1);

        // Python eklentisi kaldırılırsa uyarı + düzeltme
        var up = Path.Combine(r.ProjectDir, "MIT.uproject");
        File.WriteAllText(up, """{"FileVersion":3,"EngineAssociation":"9.9","Modules":[{"Name":"MIT","Type":"Runtime"}],"Plugins":[]}""");
        var items = HealthChecker.RunStatic(r.ProjectDir, engines);
        var py = items.First(i => i.Area == "Plugin PythonScriptPlugin");
        Assert.Equal("enable-python", py.FixId);
        var eng = items.First(i => i.Area == "Motor sürümü");
        Assert.True(eng.FixRisky, "motor değiştirme onay gerektirmeli");
        HealthFixes.Apply(r.ProjectDir, py.FixId!);
        HealthFixes.Apply(r.ProjectDir, eng.FixId!);
        using var doc = JsonDocument.Parse(File.ReadAllText(up));
        Assert.Equal("5.9", doc.RootElement.GetProperty("EngineAssociation").GetString());
        Assert.True(doc.RootElement.GetProperty("Plugins").EnumerateArray().Any(p => p.GetProperty("Name").GetString() == "PythonScriptPlugin"));
    }

    [Test("Integration")]
    public static async Task IdenticalFilesAreSkippedDifferentOnesConflict()
    {
        var r = GenerateMit(TempDir.Create());
        var src = Path.Combine(TempDir.Create(), "pack", "Content", "Props");
        Directory.CreateDirectory(src);
        File.WriteAllBytes(Path.Combine(src, "SM_Cay.uasset"), ImportTests.FakeUAsset());
        File.WriteAllBytes(Path.Combine(src, "M_Cay.uasset"), ImportTests.FakeUAsset().Concat(new byte[] { 1 }).ToArray());
        var dst = Path.Combine(r.ProjectDir, "Content", "Props");
        Directory.CreateDirectory(dst);
        File.WriteAllBytes(Path.Combine(dst, "SM_Cay.uasset"), ImportTests.FakeUAsset());
        File.WriteAllBytes(Path.Combine(dst, "M_Cay.uasset"), ImportTests.FakeUAsset().Concat(new byte[] { 2 }).ToArray());
        var plan = await new TransactionalImporter().PlanAsync(r.ProjectDir, [Path.GetDirectoryName(Path.GetDirectoryName(src))!], null, default);
        var same = plan.Items.Single(i => i.TargetName == "SM_Cay.uasset");
        var diff = plan.Items.Single(i => i.TargetName == "M_Cay.uasset");
        Assert.True(same.Identical && !same.Selected && !same.Conflict);
        Assert.True(diff.Conflict && !diff.Identical);
        Assert.Contains("SHA-256 farklı", diff.Reason);
        Assert.Equal("Material", AssetClassifier.SubtypeFromName("M_Cay"));
        Assert.Equal("UI", AssetClassifier.SubtypeFromName("WBP_Phone"));
        Assert.Equal("Cinematic", AssetClassifier.SubtypeFromName("LS_Intro"));
    }

    [Test("Security")]
    public static async Task PrototypeRestoreRefusesNonEmptyTarget()
    {
        var dir = TempDir.Create();
        File.WriteAllText(Path.Combine(dir, "keep.txt"), "kullanıcı dosyası");
        await Assert.ThrowsAsync<IOException>(() => PrototypeRestore.RestoreAsync("git", ProfileScanner.PrototypeRepo, ProfileScanner.PrototypeCommit, dir, null, default));
        await Assert.ThrowsAsync<ArgumentException>(() => PrototypeRestore.RestoreAsync("git", ProfileScanner.PrototypeRepo, "HEAD; rm -rf /", Path.Combine(dir, "new"), null, default));
        Assert.True(File.Exists(Path.Combine(dir, "keep.txt")));
    }
}
