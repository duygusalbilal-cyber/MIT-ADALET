using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Forge.Core.Backup;
using Forge.Core.Build;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Health;
using Forge.Core.Import;
using Forge.Core.Processes;
using Forge.Core.Projects;
using Forge.Core.Templates;
using Forge.Core.Text;
using Forge.Core.Unreal;
using Forge.Core.Updates;

namespace Forge.Tests;

public static class NamingTests
{
    [Test]
    public static void TurkishNamesAreNormalized()
    {
        Assert.Equal("MIT", ProjectNameNormalizer.Normalize("MİT"));
        Assert.Equal("TurkiyeDriving", ProjectNameNormalizer.Normalize("TÜRKİYE DRIVING"));
        Assert.Equal("KorkuEvi", ProjectNameNormalizer.Normalize("korku evi"));
        Assert.Equal("OperationTitan", ProjectNameNormalizer.Normalize("OPERATION TITAN"));
        Assert.Equal("G1453Fetih", ProjectNameNormalizer.Normalize("1453 fetih"));
        Assert.Equal("Cagri_Sogus", ProjectNameNormalizer.Normalize("çağrı_söğüş"));
    }

    [Test]
    public static void LongAndReservedNames()
    {
        var n = ProjectNameNormalizer.Normalize("Çok Uzun Bir Oyun Adı Yirmi Karakteri Aşar");
        Assert.True(n.Length <= ProjectNameNormalizer.MaxLength, n);
        Assert.Equal(0, ProjectNameNormalizer.Validate(n).Count);
        Assert.Equal("EngineGame", ProjectNameNormalizer.Normalize("engine"));
        Assert.True(ProjectNameNormalizer.Validate("Engine").Count > 0);
        Assert.True(ProjectNameNormalizer.Validate("1abc").Count > 0);
        Assert.True(ProjectNameNormalizer.Validate("a-b").Count > 0);
        Assert.Equal("", ProjectNameNormalizer.Normalize("!!!"));
    }
}

public static class ManifestTests
{
    public static GameManifest Mit() => new()
    {
        DisplayName = "MİT", GenreId = "espionage", TemplateId = "investigation", Country = "Türkiye", Region = "İstanbul",
        Camera = CameraMode.ThirdPerson, VoiceLanguage = "tr", SubtitleLanguages = ["tr", "en"], Graphics = GraphicsTarget.High,
        Description = "Türkiye'de geçen üçüncü şahıs polisiye macera.", Modules = ["health"],
    };

    [Test]
    public static void JsonRoundTrip()
    {
        var m = Mit();
        var back = GameManifest.FromJson(m.ToJson());
        Assert.Equal("MİT", back.DisplayName);
        Assert.Equal("investigation", back.TemplateId);
        Assert.Equal(CameraMode.ThirdPerson, back.Camera);
        Assert.Contains("\"camera\": \"ThirdPerson\"", m.ToJson());
    }

    [Test]
    public static void InvalidManifestRejected()
    {
        Assert.Throws<InvalidDataException>(() => GameManifest.FromJson("""{ "schemaVersion": 1, "displayName": "", "templateId": "nope", "modules": ["warp-drive"] }"""));
        var m = Mit(); m.TargetPlatform = "PS5";
        Assert.True(m.Validate().Any(e => e.Contains("Win64")));
    }

    [Test]
    public static void ModuleResolutionAddsDependenciesAndRejectsUnimplemented()
    {
        var (res, rej) = ModuleCatalog.Resolve(["multiplayer", "minimap", "inventory"]);
        Assert.Equal(ModuleCatalog.Core, res[0]);
        Assert.True(res.IndexOf("health") < res.IndexOf("multiplayer"), "health multiplayer'dan önce gelmeli");
        Assert.True(res.Contains("inventory"));
        Assert.True(rej.Contains("minimap"));
        Assert.False(res.Contains("minimap"));
    }

    [Test]
    public static void CatalogHasAtLeastThreeImplementedTemplatesAnd16Genres()
    {
        Assert.True(GameCatalog.Templates.Count(t => t.Support == SupportLevel.Implemented) >= 3);
        Assert.Equal(16, GameCatalog.Genres.Count);
        foreach (var g in GameCatalog.Genres) Assert.True(GameCatalog.FindTemplate(g.TemplateId) is not null, g.Id);
    }

    [Test]
    public static void IdeaAnalyzerMapsKnownAndFlagsUnsupported()
    {
        var a = IdeaAnalyzer.Analyze("Türkiye'de geçen, üçüncü şahıs kamera ile oynanan, Türkçe konuşan karakterlere ve gerçekçi şehir atmosferine sahip bir polisiye macera oyunu. Oyunda araçlar, NPC'ler, restoranlar, görevler ve diyaloglar olsun.");
        Assert.Equal(CameraMode.ThirdPerson, a.Camera);
        Assert.Equal("detective", a.GenreId);
        foreach (var m in new[] { "vehicle", "npc", "quest", "dialogue" }) Assert.True(a.SuggestedModules.Contains(m), m);
        Assert.True(a.Requirements.Any(r => r.Contains("Restoran")), "restoran gereksinim olmalı");
        Assert.True(a.Requirements.Any(r => r.Contains("şehir")), "gerçek şehir modeli gereksinim olmalı");
    }

    [Test]
    public static void LocalizationSwitches()
    {
        try
        {
            Loc.Current = UiLanguage.English;
            Assert.Equal("Third Person Starter", GameCatalog.FindTemplate("third-person")!.Name);
            Loc.Current = UiLanguage.Turkish;
            Assert.Equal("Üçüncü Şahıs Başlangıç", GameCatalog.FindTemplate("third-person")!.Name);
        }
        finally { Loc.Current = UiLanguage.Turkish; }
    }
}

public static class TemplateTests
{
    [Test]
    public static void ConditionalBlocks()
    {
        var src = "a\n// @forge-if x\nb\n// @forge-if y\nc\n// @forge-else\nd\n// @forge-endif\n// @forge-endif\n// @forge-if !x\ne\n// @forge-endif\n{{P}}\n";
        var tok = new Dictionary<string, string> { ["P"] = "Z" };
        Assert.Equal("a\nb\nd\nZ\n", TemplateProcessor.Process(src, tok, new HashSet<string> { "x" }));
        Assert.Equal("a\ne\nZ\n", TemplateProcessor.Process(src, tok, new HashSet<string>()));
        Assert.Equal("a\nb\nc\nZ\n", TemplateProcessor.Process(src, tok, new HashSet<string> { "x", "y" }));
        Assert.True(TemplateProcessor.Evaluate("a|b", new HashSet<string> { "b" }));
        Assert.False(TemplateProcessor.Evaluate("a,b", new HashSet<string> { "b" }));
    }

    [Test]
    public static void MalformedTemplatesThrow()
    {
        Assert.Throws<FormatException>(() => TemplateProcessor.Process("// @forge-if a\nx\n", new Dictionary<string, string>(), new HashSet<string>()));
        Assert.Throws<FormatException>(() => TemplateProcessor.Process("// @forge-endif\n", new Dictionary<string, string>(), new HashSet<string>()));
        Assert.Throws<KeyNotFoundException>(() => TemplateProcessor.Process("{{MISSING}}\n", new Dictionary<string, string>(), new HashSet<string>()));
    }
}

public static class GeneratorTests
{
    private static ProjectGenerator Gen() => new(TemplateLibrary.FromAppDirectory());

    [Test]
    public static void GeneratesValidUnrealProjectForMit()
    {
        var parent = TempDir.Create();
        var r = Gen().Generate(ManifestTests.Mit(), parent, "5.9");
        Assert.Equal("MIT", r.ProjectName);
        Assert.True(File.Exists(r.UProjectPath));
        using var doc = JsonDocument.Parse(File.ReadAllText(r.UProjectPath));
        Assert.Equal(3, doc.RootElement.GetProperty("FileVersion").GetInt32());
        Assert.Equal("5.9", doc.RootElement.GetProperty("EngineAssociation").GetString());
        Assert.Equal("MIT", doc.RootElement.GetProperty("Modules")[0].GetProperty("Name").GetString());
        Assert.True(doc.RootElement.GetProperty("Plugins").EnumerateArray().Any(p => p.GetProperty("Name").GetString() == "PythonScriptPlugin"));

        foreach (var f in new[] { "Source/MIT.Target.cs", "Source/MITEditor.Target.cs", "Source/MIT/MIT.Build.cs", "Source/MIT/MIT.cpp",
                     "Source/MIT/Public/MITCharacter.h", "Source/MIT/Private/MITGameMode.cpp", "Source/MIT/Public/MITSaveGame.h",
                     "Source/MIT/Public/ForgeQuestSubsystem.h", "Source/MIT/Public/ForgeDialogueComponent.h", "Source/MIT/Public/ForgeNPCCharacter.h",
                     "Config/DefaultEngine.ini", "Config/DefaultGame.ini", "Config/DefaultInput.ini", "Scripts/Forge/forge_import.py",
                     "Scripts/Forge/forge_create_map.py", "Docs/ProjectPlan.md", "forge.project.json", ".gitattributes" })
            Assert.True(File.Exists(Path.Combine(r.ProjectDir, f)), "eksik: " + f);

        var build = File.ReadAllText(Path.Combine(r.ProjectDir, "Source/MIT/MIT.Build.cs"));
        Assert.Contains("\"EnhancedInput\"", build);
        Assert.Contains("\"NavigationSystem\"", build);
        Assert.Contains("\"AIModule\"", build);
        var ini = File.ReadAllText(Path.Combine(r.ProjectDir, "Config/DefaultEngine.ini"));
        Assert.Contains("GlobalDefaultGameMode=/Script/MIT.MITGameMode", ini);
        Assert.Contains("GameInstanceClass=/Script/MIT.MITGameInstance", ini);
        var state = ForgeProjectState.Load(r.ProjectDir)!;
        Assert.Equal(StepStatus.NotChecked, state.CppBuild);
        Assert.Equal(StepStatus.NotChecked, state.MapCreated);
        Assert.False(Directory.GetDirectories(parent).Any(d => Path.GetFileName(d).StartsWith(".forge-staging")), "geçici klasör kalmamalı");
        // .uasset taklidi yapılmaz
        Assert.Equal(0, Directory.GetFiles(r.ProjectDir, "*.uasset", SearchOption.AllDirectories).Length + Directory.GetFiles(r.ProjectDir, "*.umap", SearchOption.AllDirectories).Length);
    }

    [Test]
    public static void FolderConflictIsReportedNotOverwritten()
    {
        var parent = TempDir.Create();
        Gen().Generate(ManifestTests.Mit(), parent, "5.9");
        var marker = Path.Combine(parent, "MIT", "user-file.txt");
        File.WriteAllText(marker, "kullanıcı verisi");
        Assert.Throws<FolderConflictException>(() => Gen().Generate(ManifestTests.Mit(), parent, "5.9"));
        Assert.True(File.Exists(marker));
        var r2 = Gen().Generate(ManifestTests.Mit(), parent, "5.9", "MIT2");
        Assert.Equal("MIT2", r2.ProjectName);
    }

    /// <summary>
    /// Tüm şablon × kamera × modül kombinasyonları: işaretçi/değişken kalmamalı, süslü parantezler dengeli olmalı,
    /// projeye ait her #include gerçekten üretilmiş bir dosyayı göstermeli. (Gerçek C++ derlemesinin yerini TUTMAZ.)
    /// </summary>
    [Test]
    public static void AllCombinationsProduceConsistentSources()
    {
        var parent = TempDir.Create();
        var all = ModuleCatalog.All.Where(m => m.Support != SupportLevel.NotImplemented && m.Id != ModuleCatalog.Core).Select(m => m.Id).ToList();
        var combos = new List<(string T, CameraMode C, List<string> M)>();
        foreach (var t in GameCatalog.Templates)
            foreach (var c in new[] { CameraMode.ThirdPerson, CameraMode.FirstPerson })
            {
                combos.Add((t.Id, c, new()));
                combos.Add((t.Id, c, all));
            }
        foreach (var single in all) combos.Add(("third-person", CameraMode.ThirdPerson, [single]));
        int i = 0;
        var includeRx = new Regex("^#include \"([^\"]+)\"", RegexOptions.Multiline);
        foreach (var (t, c, mods) in combos)
        {
            var m = ManifestTests.Mit();
            m.TemplateId = t; m.Camera = c; m.Modules = mods; m.DisplayName = "Combo" + i++;
            var r = Gen().Generate(m, parent, "5.9");
            var sources = Directory.GetFiles(Path.Combine(r.ProjectDir, "Source"), "*.*", SearchOption.AllDirectories).ToList();
            var headers = sources.Where(s => s.EndsWith(".h")).Select(Path.GetFileName).ToHashSet();
            foreach (var f in sources)
            {
                var text = File.ReadAllText(f);
                Assert.DoesNotContain("{{", text, $"{t}/{c}: değişken kaldı {f}");
                Assert.DoesNotContain("@forge-", text, $"{t}/{c}: işaretçi kaldı {f}");
                Assert.Equal(text.Count(ch => ch == '{'), text.Count(ch => ch == '}'), $"parantez dengesi {f}");
                foreach (Match inc in includeRx.Matches(text))
                {
                    var h = inc.Groups[1].Value;
                    if ((h.StartsWith("Forge") || h.StartsWith(r.ProjectName)) && !h.EndsWith(".generated.h"))
                        Assert.True(headers.Contains(h), $"{t}/{c}/{string.Join('+', mods)}: {Path.GetFileName(f)} → eksik başlık {h}");
                }
            }
            var buildCs = File.ReadAllText(Path.Combine(r.ProjectDir, "Source", r.ProjectName, r.ProjectName + ".Build.cs"));
            if (headers.Contains("ForgeVehiclePawn.h")) Assert.Contains("ChaosVehicles", buildCs);
            if (headers.Contains("ForgeNPCAIController.h")) Assert.Contains("AIModule", buildCs);
            var character = File.ReadAllText(Path.Combine(r.ProjectDir, "Source", r.ProjectName, "Public", r.ProjectName + "Character.h"));
            Assert.Contains($"bFirstPerson = {(c == CameraMode.FirstPerson ? "true" : "false")};", character);
        }
    }

    [Test]
    public static void AddModuleRespectsUserEdits()
    {
        var parent = TempDir.Create();
        var m = ManifestTests.Mit(); m.TemplateId = "third-person"; m.Modules = new();
        var r = Gen().Generate(m, parent, "5.9");
        var charCpp = Path.Combine(r.ProjectDir, "Source/MIT/Private/MITCharacter.cpp");
        File.AppendAllText(charCpp, "\n// kullanıcı değişikliği\n");
        var rep = Gen().AddModules(r.ProjectDir, ["inventory"]);
        Assert.True(rep.Modules.Contains("inventory"));
        Assert.True(File.Exists(Path.Combine(r.ProjectDir, "Source/MIT/Public/ForgeInventoryComponent.h")));
        Assert.True(rep.Conflicts.Contains("Source/MIT/Private/MITCharacter.cpp"), "değiştirilmiş dosya çakışma olarak bildirilmeli");
        Assert.Contains("kullanıcı değişikliği", File.ReadAllText(charCpp));
        Assert.True(File.Exists(charCpp + ".forge-new"));
        Assert.True(rep.Written.Contains("Source/MIT/Public/MITCharacter.h"), "değiştirilmemiş dosya güncellenmeli");
    }
}

public static class ZipTests
{
    private static string MakeZip(params (string Name, string Content, int? UnixMode)[] entries)
    {
        var p = Path.Combine(TempDir.Create(), "t.zip");
        using var fs = File.Create(p);
        using var z = new ZipArchive(fs, ZipArchiveMode.Create);
        foreach (var (n, c, mode) in entries)
        {
            var e = z.CreateEntry(n);
            if (mode is { } md) e.ExternalAttributes = md << 16;
            using var w = new StreamWriter(e.Open());
            w.Write(c);
        }
        return p;
    }

    [Test("Security")]
    public static void ZipSlipIsBlocked()
    {
        foreach (var bad in new[] { "../evil.txt", "a/../../evil.txt", "/etc/passwd", "C:/Windows/evil.dll", "a\\..\\..\\x", "file.txt:ads", "CON." })
        {
            var z = MakeZip(("ok.txt", "1", null), (bad, "x", null));
            Assert.Throws<UnsafeArchiveException>(() => SafeZip.Inspect(z));
        }
    }

    [Test("Security")]
    public static async Task SymlinkAndDuplicatesBlockedValidExtracts()
    {
        var link = MakeZip(("link", "/etc/passwd", 0xA1FF));
        Assert.Throws<UnsafeArchiveException>(() => SafeZip.Inspect(link));
        var dup = MakeZip(("a.txt", "1", null), ("A.txt", "2", null));
        Assert.Throws<UnsafeArchiveException>(() => SafeZip.Inspect(dup));
        var good = MakeZip(("Content/Characters/Hero/T_Hero.png", "png", null), ("./x/y.txt", "y", null));
        var dest = TempDir.Create();
        var files = await SafeZip.ExtractAsync(good, dest, null, default);
        Assert.Equal(2, files.Count);
        Assert.True(File.Exists(Path.Combine(dest, "Content", "Characters", "Hero", "T_Hero.png")));
    }

    [Test("Security")]
    public static void CorruptArchiveRejected()
    {
        var p = Path.Combine(TempDir.Create(), "bad.zip");
        File.WriteAllBytes(p, Encoding.ASCII.GetBytes("PK\u0003\u0004 bu bir zip değil"));
        Assert.Throws<UnsafeArchiveException>(() => SafeZip.Inspect(p));
    }

    [Test("Security")]
    public static void ZipBombRatioRejected()
    {
        var p = Path.Combine(TempDir.Create(), "bomb.zip");
        using (var fs = File.Create(p))
        using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            var e = z.CreateEntry("zeros.bin", CompressionLevel.SmallestSize);
            using var s = e.Open();
            var buf = new byte[1 << 20];
            for (int i = 0; i < 64; i++) s.Write(buf);
        }
        Assert.Throws<UnsafeArchiveException>(() => SafeZip.Inspect(p, new ZipLimits { MaxCompressionRatio = 50 }));
    }
}

public static class HashAndCopyTests
{
    [Test]
    public static void Sha256KnownVector() =>
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", FileHasher.Sha256OfString("abc"));

    [Test("Integration")]
    public static async Task LargeStreamingCopyReportsRealBytes()
    {
        var dir = TempDir.Create();
        var src = Path.Combine(dir, "big.bin");
        var rnd = new Random(1);
        var buf = new byte[1 << 20];
        await using (var fs = File.Create(src)) for (int i = 0; i < 48; i++) { rnd.NextBytes(buf); await fs.WriteAsync(buf); }
        long reported = 0;
        var h = await FileHasher.CopyWithHashAsync(src, Path.Combine(dir, "out", "big.bin"), new SyncProgress(n => reported += n), default);
        Assert.Equal(48L << 20, reported);
        Assert.Equal(FileHasher.Sha256OfFile(src), h);
        Assert.Equal(h, FileHasher.Sha256OfFile(Path.Combine(dir, "out", "big.bin")));
        Assert.False(File.Exists(Path.Combine(dir, "out", "big.bin.part")));
    }

    internal sealed class SyncProgress(Action<long> a) : IProgress<long> { public void Report(long v) => a(v); }
}

public static class ImportTests
{
    internal static byte[] FakeUAsset() => [0xC1, 0x83, 0x2A, 0x9E, 0, 0, 0, 0];

    private static (string Project, string Source) Setup()
    {
        var root = TempDir.Create();
        var m = ManifestTests.Mit();
        var r = new ProjectGenerator(TemplateLibrary.FromAppDirectory()).Generate(m, Path.Combine(root, "projects"), "5.9");
        var src = Path.Combine(root, "pack");
        Directory.CreateDirectory(Path.Combine(src, "Content", "Characters", "Hero"));
        File.WriteAllBytes(Path.Combine(src, "Content", "Characters", "Hero", "SK_Hero.uasset"), FakeUAsset());
        File.WriteAllBytes(Path.Combine(src, "Content", "Characters", "Hero", "M_Hero.uasset"), FakeUAsset());
        Directory.CreateDirectory(Path.Combine(src, "Source", "Public"));
        File.WriteAllText(Path.Combine(src, "Source", "Public", "MyThing.h"), "#pragma once\n");
        File.WriteAllText(Path.Combine(src, "notes.mp3"), "x");
        File.WriteAllText(Path.Combine(src, "run.bat"), "echo pwned");
        File.WriteAllBytes(Path.Combine(src, "Fake.uasset"), [1, 2, 3, 4]);
        return (r.ProjectDir, src);
    }

    [Test]
    public static void ClassifierUsesContentNotJustExtension()
    {
        var d = TempDir.Create();
        var fake = Path.Combine(d, "x.uasset"); File.WriteAllBytes(fake, [0, 1, 2, 3]);
        Assert.Equal(ImportMethod.Unsupported, AssetClassifier.Classify(fake).Method);
        var skin = Path.Combine(d, "Hero.fbx"); File.WriteAllBytes(skin, Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0...Vertices...Deformer...Skin...Cluster"));
        Assert.Equal(AssetKind.SkeletalMesh, AssetClassifier.Classify(skin).Kind);
        var anim = Path.Combine(d, "Run.fbx"); File.WriteAllBytes(anim, Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0...AnimationStack...AnimationCurveNode...AnimationCurve"));
        Assert.Equal(AssetKind.Animation, AssetClassifier.Classify(anim).Kind);
        var stat = Path.Combine(d, "Chair.fbx"); File.WriteAllBytes(stat, Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0...Vertices...PolygonVertexIndex"));
        Assert.Equal(AssetKind.StaticMesh, AssetClassifier.Classify(stat).Kind);
        Assert.Equal(ImportMethod.Unsupported, AssetClassifier.Classify(Path.Combine(d, "a.exe")).Method);
        Assert.Equal("SK_Hero", TransactionalImporter.AssetName(AssetKind.SkeletalMesh, "sk_hero"));
        Assert.Equal("T_Brick_Wall", TransactionalImporter.AssetName(AssetKind.Texture, "brick wall"));
    }

    [Test("Integration")]
    public static async Task CopyImportCommitsAndPreservesContentPaths()
    {
        var (project, src) = Setup();
        var imp = new TransactionalImporter();
        var plan = await imp.PlanAsync(project, [src], null, default);
        var hero = plan.Items.Single(i => i.TargetName == "SK_Hero.uasset");
        Assert.Equal("Content/Characters/Hero", hero.TargetFolder);
        Assert.Equal(ImportMethod.Unsupported, plan.Items.Single(i => i.TargetName.EndsWith(".bat")).Method);
        Assert.Equal(ImportMethod.Unsupported, plan.Items.Single(i => i.SourcePath.EndsWith("Fake.uasset")).Method);
        Assert.Equal("Source/MIT/Public", plan.Items.Single(i => i.TargetName == "MyThing.h").TargetFolder);
        var j = await imp.ExecuteAsync(plan, false, null, null, default);
        Assert.Equal(TxState.Committed, j.State);
        Assert.True(File.Exists(Path.Combine(project, "Content/Characters/Hero/SK_Hero.uasset")));
        Assert.False(File.Exists(Path.Combine(project, "run.bat")));
        Assert.Equal(FileHasher.Sha256OfFile(Path.Combine(src, "Content/Characters/Hero/M_Hero.uasset")), FileHasher.Sha256OfFile(Path.Combine(project, "Content/Characters/Hero/M_Hero.uasset")));

        // Undo: kesinleşmiş aktarım geri alınır
        TransactionalImporter.Undo(project, j.Id);
        Assert.False(File.Exists(Path.Combine(project, "Content/Characters/Hero/SK_Hero.uasset")));
    }

    [Test("Integration")]
    public static async Task ConflictsRequireConsentAndReplaceIsReversible()
    {
        var (project, src) = Setup();
        var existing = Path.Combine(project, "Content/Characters/Hero/SK_Hero.uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(existing)!);
        var original = FakeUAsset().Concat(new byte[] { 9, 9, 9 }).ToArray();
        File.WriteAllBytes(existing, original);
        var imp = new TransactionalImporter();
        var plan = await imp.PlanAsync(project, [src], null, default);
        Assert.True(plan.Items.Single(i => i.TargetName == "SK_Hero.uasset").Conflict);
        await Assert.ThrowsAsync<InvalidOperationException>(() => imp.ExecuteAsync(plan, false, null, null, default));
        var j = await imp.ExecuteAsync(plan, true, null, null, default);
        Assert.Equal(TxState.Committed, j.State);
        Assert.Equal(8, File.ReadAllBytes(existing).Length);
        TransactionalImporter.Undo(project, j.Id);
        Assert.Equal(Convert.ToHexString(original), Convert.ToHexString(File.ReadAllBytes(existing)));
    }

    [Test("Integration")]
    public static async Task FailedEditorImportRollsBackEverything()
    {
        var (project, src) = Setup();
        File.WriteAllBytes(Path.Combine(src, "Content", "brick.png"), [0x89, 0x50, 0x4E, 0x47]);
        var imp = new TransactionalImporter();
        var plan = await imp.PlanAsync(project, [src], null, default);
        Assert.True(plan.Items.Any(i => i.Method == ImportMethod.EditorImport));
        // Editor yoksa: aktarım başlamadan reddedilir
        await Assert.ThrowsAsync<InvalidOperationException>(() => imp.ExecuteAsync(plan, false, null, null, default));
        // Editor "başarılı" der ama .uasset diskte yok → doğrulama başarısız → tüm işlem geri alınır
        var j = await imp.ExecuteAsync(plan, false, (req, ct) =>
        {
            Directory.CreateDirectory(Path.Combine(project, "Content", "Textures"));
            File.WriteAllText(Path.Combine(project, "Content", "Textures", "Leftover.uasset"), "editor çöpü");
            return Task.FromResult(new EditorImportResponse(true, new JsonObject { ["ok"] = true, ["tasks"] = new JsonArray(new JsonObject { ["id"] = 0, ["ok"] = true }) }, null));
        }, null, default);
        Assert.Equal(TxState.RolledBack, j.State);
        Assert.False(File.Exists(Path.Combine(project, "Content/Characters/Hero/SK_Hero.uasset")), "kopyalanan dosya geri alınmalı");
        Assert.False(File.Exists(Path.Combine(project, "Content", "Textures", "Leftover.uasset")), "Editor'un bıraktığı dosya da silinmeli");
        Assert.Equal(ItemStatus.Failed, j.Items.Single(i => i.Method == ImportMethod.EditorImport).Status);
    }

    [Test("Integration")]
    public static async Task InterruptedTransactionIsRecoveredOnStartup()
    {
        var (project, src) = Setup();
        var imp = new TransactionalImporter();
        var plan = await imp.PlanAsync(project, [src], null, default);
        var j = await imp.ExecuteAsync(plan, false, null, null, default);
        // Çökmeyi taklit et: günlüğü "InProgress" durumuna çek
        var dir = Path.Combine(TransactionalImporter.TxRoot(project), j.Id);
        var journal = TxJournal.Load(dir)!;
        journal.State = TxState.InProgress;
        journal.Save(dir);
        var recovered = TransactionalImporter.RecoverInterrupted(project);
        Assert.Equal(1, recovered.Count);
        Assert.Equal(TxState.RolledBack, TxJournal.Load(dir)!.State);
        Assert.False(File.Exists(Path.Combine(project, "Content/Characters/Hero/SK_Hero.uasset")));
    }

    [Test("Integration")]
    public static async Task ZipImportGoesThroughSafeExtraction()
    {
        var (project, _) = Setup();
        var zipPath = Path.Combine(TempDir.Create(), "pack.zip");
        using (var fs = File.Create(zipPath))
        using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            using (var s = z.CreateEntry("Content/Props/SM_Box.uasset").Open()) s.Write(FakeUAsset());
            using (var s = z.CreateEntry("../../escape.uasset").Open()) s.Write(FakeUAsset());
        }
        var plan = await new TransactionalImporter().PlanAsync(project, [zipPath], null, default);
        Assert.Equal(0, plan.Items.Count);
        Assert.True(plan.Warnings.Any(w => w.Contains("ZIP Slip")), "ZIP Slip uyarısı beklenir");
    }
}

public static class BackupTests
{
    [Test("Integration")]
    public static async Task BackupVerifyTamperRestore()
    {
        var root = TempDir.Create();
        var r = new ProjectGenerator(TemplateLibrary.FromAppDirectory()).Generate(ManifestTests.Mit(), Path.Combine(root, "p"), "5.9");
        Directory.CreateDirectory(Path.Combine(r.ProjectDir, "Binaries", "Win64"));
        File.WriteAllText(Path.Combine(r.ProjectDir, "Binaries", "Win64", "big.dll"), "derleme çıktısı");
        var b = await BackupService.CreateAsync(r.ProjectDir, Path.Combine(root, "backups"), "ilk", null, default);
        Assert.False(b.Manifest.Files.Keys.Any(k => k.StartsWith("Binaries")), "Binaries yedeklenmemeli");
        Assert.True(b.Manifest.Files.ContainsKey("MIT.uproject"));
        Assert.Equal(0, (await BackupService.VerifyAsync(b.ZipPath, default)).Count);
        Assert.Equal(1, BackupService.List(Path.Combine(root, "backups")).Count);

        // Projeyi boz, geri yükle
        File.Delete(r.UProjectPath);
        var (dir, safety) = await BackupService.RestoreAsync(b.ZipPath, r.ProjectDir, Path.Combine(root, "backups"), default);
        Assert.True(File.Exists(Path.Combine(dir, "MIT.uproject")));
        Assert.True(safety is not null, "geri yükleme öncesi güvenlik yedeği alınmalı");

        // Kurcalanmış yedek reddedilir
        var tampered = Path.Combine(root, "tampered.zip");
        File.Copy(b.ZipPath, tampered);
        using (var z = ZipFile.Open(tampered, ZipArchiveMode.Update))
        {
            z.GetEntry("MIT.uproject")!.Delete();
            using var w = new StreamWriter(z.CreateEntry("MIT.uproject").Open());
            w.Write("{}");
        }
        Assert.True((await BackupService.VerifyAsync(tampered, default)).Count > 0);
        await Assert.ThrowsAsync<InvalidDataException>(() => BackupService.RestoreAsync(tampered, Path.Combine(root, "x"), Path.Combine(root, "backups"), default));
    }
}

public static class BuildTests
{
    [Test]
    public static void BuildCookRunArguments()
    {
        var a = BuildCookRun.Arguments(new PackageOptions { UProjectPath = @"D:\UnrealProjects\MIT\MIT.uproject", OutputDir = @"D:\Out\MIT", Config = BuildConfig.Shipping });
        foreach (var x in new[] { "BuildCookRun", "-build", "-cook", "-stage", "-package", "-archive", "-pak", "-platform=Win64", "-clientconfig=Shipping", "-archivedirectory=D:\\Out\\MIT", "-project=D:\\UnrealProjects\\MIT\\MIT.uproject" })
            Assert.True(a.Contains(x), x);
        Assert.Throws<NotSupportedException>(() => BuildCookRun.Arguments(new PackageOptions { UProjectPath = "a", OutputDir = "b", Platform = "Linux" }));
    }

    [Test]
    public static void StageAndExitCodeParsing()
    {
        Assert.Equal(PackageStage.Cook, BuildCookRun.DetectStage("********** COOK COMMAND STARTED **********"));
        Assert.Equal(PackageStage.Done, BuildCookRun.DetectStage("BUILD SUCCESSFUL"));
        Assert.Equal(null, BuildCookRun.DetectStage("LogInit: Display: hello"));
        var ec = BuildCookRun.ParseExitCode("AutomationTool exiting with ExitCode=25 (Error_UnknownCookFailure)");
        Assert.Equal(25, ec!.Value.Code);
        Assert.Equal("Error_UnknownCookFailure", ec.Value.Name);
    }

    [Test]
    public static void PackageVerifierDoesNotTrustLoneExe()
    {
        var d = TempDir.Create();
        Directory.CreateDirectory(Path.Combine(d, "Windows"));
        File.WriteAllText(Path.Combine(d, "Windows", "MIT.exe"), "x");
        var v = PackageVerifier.Verify(d, "MIT", true);
        Assert.False(v.Ok, "tek EXE yeterli sayılmamalı");
        Directory.CreateDirectory(Path.Combine(d, "Windows", "MIT", "Binaries", "Win64"));
        File.WriteAllText(Path.Combine(d, "Windows", "MIT", "Binaries", "Win64", "MIT-Win64-Shipping.exe"), "x");
        Directory.CreateDirectory(Path.Combine(d, "Windows", "MIT", "Content", "Paks"));
        File.WriteAllText(Path.Combine(d, "Windows", "MIT", "Content", "Paks", "MIT-Windows.pak"), "x");
        Directory.CreateDirectory(Path.Combine(d, "Windows", "Engine"));
        Assert.True(PackageVerifier.Verify(d, "MIT", true).Ok);
    }

    [Test]
    public static void BatchArgumentsAreSanitized()
    {
        Assert.Throws<ArgumentException>(() => ProcessRunner.RunBatchAsync("x.bat", ["-a=b&calc"]));
        Assert.Equal("-script=\"C:/a b/x.py\"", RawArguments.KeyValue("-script", "C:/a b/x.py"));
        Assert.Throws<ArgumentException>(() => RawArguments.Path("a\"b"));
    }

    [Test("Integration")]
    public static async Task ProcessRunnerCapturesOutputAndCancels()
    {
        var (exe, args, sleep) = OperatingSystem.IsWindows()
            ? ("cmd.exe", new[] { "/c", "echo merhaba" }, new[] { "/c", "ping -n 30 127.0.0.1 >nul" })
            : ("/bin/sh", new[] { "-c", "echo merhaba" }, new[] { "-c", "sleep 30" });
        var r = await ProcessRunner.RunAsync(exe, args);
        Assert.True(r.Success);
        Assert.Equal("merhaba", r.Output[0].Trim());
        using var cts = new CancellationTokenSource(500);
        var c = await ProcessRunner.RunAsync(exe, sleep, ct: cts.Token);
        Assert.True(c.Cancelled);
        Assert.True(c.Duration < TimeSpan.FromSeconds(10));
    }
}

public static class EngineTests
{
    [Test]
    public static void ParsersReadEpicFormats()
    {
        var v = EngineDiscovery.ParseBuildVersion("""{"MajorVersion":5,"MinorVersion":9,"PatchVersion":1,"Changelist":0,"BranchName":"++UE5+Release-5.9"}""");
        Assert.Equal("5.9.1", v.ToString());
        var l = EngineDiscovery.ParseLauncherInstalled("""{"InstallationList":[{"InstallLocation":"C:\\Program Files\\Epic Games\\UE_5.9","AppName":"UE_5.9"},{"InstallLocation":"D:\\Games\\Fortnite","AppName":"Fortnite"}]}""");
        Assert.Equal(1, l.Count);
        Assert.Equal("UE_5.9", l[0].AppName);
        Assert.Equal(SupportLevel.NotImplemented, EngineDiscovery.Compatibility(new EngineVersion(4, 27, 2)).Level);
        Assert.Equal(SupportLevel.Experimental, EngineDiscovery.Compatibility(new EngineVersion(5, 9, 0)).Level);
    }

    public static string FakeEngine(string root, string ver = """{"MajorVersion":5,"MinorVersion":9,"PatchVersion":0}""")
    {
        Directory.CreateDirectory(Path.Combine(root, "Engine", "Build"));
        File.WriteAllText(Path.Combine(root, "Engine", "Build", "Build.version"), ver);
        return root;
    }

    [Test]
    public static void ManualEngineDiscoveryRequiresBuildVersion()
    {
        var good = FakeEngine(TempDir.Create());
        var bad = TempDir.Create();
        var list = EngineDiscovery.DiscoverAll([good, bad]);
        var e = list.Single(x => x.RootDir == Path.GetFullPath(good));
        Assert.Equal("5.9", e.Association);
        Assert.False(e.HasEditor, "Editor ikili dosyası yokken var gösterilmemeli");
        Assert.False(list.Any(x => x.RootDir == Path.GetFullPath(bad)));
    }

    [Test]
    public static void SystemProbeNeverInventsComponents()
    {
        var r = SystemProbe.Run(Path.GetTempPath(), []);
        if (!OperatingSystem.IsWindows())
        {
            Assert.True(r.VisualStudioPath is null);
            Assert.True(r.Items.Single(i => i.Name == "Visual Studio").State == CheckState.Error);
            Assert.False(r.CanBuildCpp);
        }
        Assert.True(r.Items.Count > 5);
    }
}

public static class HealthTests
{
    [Test]
    public static void UncheckedIsNeverReady()
    {
        var r = new ProjectGenerator(TemplateLibrary.FromAppDirectory()).Generate(ManifestTests.Mit(), TempDir.Create(), "5.9");
        var engine = EngineDiscovery.DiscoverAll([EngineTests.FakeEngine(TempDir.Create())]);
        var items = HealthChecker.RunStatic(r.ProjectDir, engine);
        Assert.Equal(CheckState.Ready, items.First(i => i.Area == ".uproject").State);
        Assert.Equal(CheckState.Error, items.First(i => i.Area == "Varsayılan harita").State);
        Assert.Equal(CheckState.NotChecked, items.First(i => i.Area == "C++ derlemesi").State);
        Assert.Equal(CheckState.NotChecked, items.First(i => i.Area.StartsWith("Editor referans")).State);
        Assert.Equal(CheckState.NotChecked, items.First(i => i.Area == "Paketleme").State);
        Assert.Equal(CheckState.Error, items.First(i => i.Area == "Plugin PythonScriptPlugin").State); // sahte motorda plugin yok
        var noEngine = HealthChecker.RunStatic(r.ProjectDir, []);
        Assert.Equal(CheckState.Error, noEngine.First(i => i.Area == "Motor sürümü").State);
        Assert.Equal(CheckState.NotChecked, noEngine.First(i => i.Area == "Plugin EnhancedInput").State);
    }

    [Test]
    public static void DefaultMapSetterUpdatesIni()
    {
        var r = new ProjectGenerator(TemplateLibrary.FromAppDirectory()).Generate(ManifestTests.Mit(), TempDir.Create(), "5.9");
        ForgeWorkflow.SetDefaultMap(r.ProjectDir, "/Game/Maps/Istanbul");
        var ini = File.ReadAllText(Path.Combine(r.ProjectDir, "Config", "DefaultEngine.ini"));
        Assert.Contains("GameDefaultMap=/Game/Maps/Istanbul.Istanbul", ini);
        Assert.DoesNotContain("GameDefaultMap=/Game/Maps/Main.Main", ini);
        Assert.Contains("+MapsToCook=(FilePath=\"/Game/Maps/Istanbul\")", File.ReadAllText(Path.Combine(r.ProjectDir, "Config", "DefaultGame.ini")));
    }

    [Test]
    public static void LogAnalyzerExplainsInTurkish()
    {
        var issues = LogAnalyzer.Analyze([
            "UnrealBuildTool : error : Unable to find valid 14.38 C++ toolchain for VisualStudio2022 x64",
            "D:\\MIT\\Source\\MIT\\Private\\X.cpp(12): error C2065: 'Foo': undeclared identifier",
            "LogCook: Error: Package /Game/Maps/Main failed",
            "AutomationTool exiting with ExitCode=25 (Error_UnknownCookFailure)",
        ]);
        Assert.Contains("Visual Studio", issues[0].Explanation);
        Assert.Contains("C++ derleme hatası", issues[1].Explanation);
        Assert.Contains("Cook", issues[2].Explanation);
    }
}

public static class SecurityTests
{
    [Test("Security")]
    public static void SecretsAreMasked()
    {
        var s = Redact.Secrets("push https://ghp_ABCDEFGHIJKLMNOPQRSTUVWXYZ012345@github.com/x/y.git token github_pat_11ABCDEFG0123456789_abcdefghijklmnop");
        Assert.DoesNotContain("ghp_ABCDEF", s);
        Assert.DoesNotContain("github_pat_11", s);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.DoesNotContain(profile, Redact.ForSharing(profile + "/UnrealProjects/MIT"));
    }

    [Test("Security")]
    public static void UpdateWithoutChecksumIsIgnored()
    {
        using var noSha = JsonDocument.Parse("""{"tag_name":"v9.0.0","assets":[{"name":"UNREAL-GAME-FORGE-MIT-SETUP.exe","browser_download_url":"https://x/s.exe"}]}""");
        Assert.True(UpdateService.Parse(noSha.RootElement, new Version(0, 1, 0)) is null);
        using var ok = JsonDocument.Parse("""{"tag_name":"v9.0.0","body":"n","assets":[{"name":"UNREAL-GAME-FORGE-MIT-SETUP.exe","browser_download_url":"https://x/s.exe"},{"name":"UNREAL-GAME-FORGE-MIT-SETUP.exe.sha256","browser_download_url":"https://x/s.sha"}]}""");
        Assert.Equal(new Version(9, 0, 0), UpdateService.Parse(ok.RootElement, new Version(0, 1, 0))!.Version);
        Assert.True(UpdateService.Parse(ok.RootElement, new Version(9, 0, 0)) is null);
        using var mit = JsonDocument.Parse(ok.RootElement.GetRawText().Replace("v9.0.0", "mit-v9.1.0"));
        Assert.Equal(new Version(9, 1, 0), UpdateService.Parse(mit.RootElement, new Version(0, 1, 0))!.Version);
    }

    [Test("Security")]
    public static void OperationReportIsMasked()
    {
        var dir = TempDir.Create();
        var log = new OperationLog(dir);
        var op = log.Start("Test", "MIT", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/x");
        log.Line(op, "token ghp_ABCDEFGHIJKLMNOPQRSTUVWXYZ012345");
        log.Finish(op, OperationResult.Failed, "error C2065");
        var zip = Path.Combine(dir, "r.zip");
        OperationLog.ExportZip([op], zip);
        using var z = ZipFile.OpenRead(zip);
        var all = string.Concat(z.Entries.Select(e => new StreamReader(e.Open()).ReadToEnd()));
        Assert.DoesNotContain("ghp_ABCDEF", all);
        Assert.Contains("summary", string.Join(",", z.Entries.Select(e => e.Name)));
        Assert.Equal(1, log.Recent().Count);
    }
}
