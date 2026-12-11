using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using Forge.Core.Backup;
using Forge.Core.Build;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Health;
using Forge.Core.Projects;
using Forge.Core.Unreal;
using Forge.Desktop.Infrastructure;
using Microsoft.Win32;

namespace Forge.Desktop.ViewModels;

public sealed class MapsViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public IReadOnlyList<MapLayoutInfo> Layouts => GameCatalog.MapLayouts;
    private MapLayoutInfo? _layout = GameCatalog.FindMap("test-arena");
    public MapLayoutInfo? Layout { get => _layout; set => Set(ref _layout, value); }
    public string MapName { get; set; } = "Main";
    public bool MakeDefault { get; set; } = true;
    public ObservableCollection<string> ExistingMaps { get; } = new();
    public ObservableCollection<StepReport> Results { get; } = new();
    public ICommand CreateCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand SetDefaultCommand { get; }

    public MapsViewModel()
    {
        CreateCommand = new AsyncCommand(_ => CreateAsync(), _ => !S.IsBusy && Layout?.Support != SupportLevel.NotImplemented);
        RefreshCommand = new RelayCommand(_ => OnShown());
        SetDefaultCommand = new RelayCommand(p =>
        {
            if (p is not string m || !S.HasProject) return;
            ForgeWorkflow.SetDefaultMap(S.CurrentProject!.Dir, m);
            MessageBox.Show(Loc.T($"Varsayılan harita: {m}", $"Default map: {m}"));
        });
        OnShown();
    }

    public void OnShown()
    {
        ExistingMaps.Clear();
        if (!S.HasProject) return;
        var content = Path.Combine(S.CurrentProject!.Dir, "Content");
        if (!Directory.Exists(content)) return;
        foreach (var f in Directory.EnumerateFiles(content, "*.umap", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(content, f).Replace('\\', '/');
            ExistingMaps.Add("/Game/" + rel[..^5]);
        }
    }

    private async Task CreateAsync()
    {
        var p = S.RequireProject();
        var engine = S.RequireEngineFor(p.Dir);
        var st = ForgeProjectState.Load(p.Dir);
        if (st is not null && st.CppBuild != StepStatus.Ready && Directory.Exists(Path.Combine(p.Dir, "Source")))
        {
            if (MessageBox.Show(Loc.T("C++ kodu henüz başarıyla derlenmedi. Editor modülleri yükleyemezse harita oluşturma başarısız olur. Yine de denensin mi?", "C++ has not been built successfully. Try anyway?"), "Unreal Game Forge", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        }
        await S.RunAsync(Loc.T("Harita oluşturuluyor (Unreal Editor)", "Creating map (Unreal Editor)"), async ct =>
        {
            var r = await S.Workflow.CreateMapAsync(p.Dir, engine, Layout!.Id, MapName, MakeDefault, S.Console.Add, ct);
            S.OnUi(() => { Results.Insert(0, r); OnShown(); });
        });
    }
}

public sealed class SystemsViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<ModuleChoice> Modules { get; } = new();
    private string _report = "";
    public string Report { get => _report; set => Set(ref _report, value); }
    public ICommand InstallCommand { get; }

    public SystemsViewModel()
    {
        InstallCommand = new AsyncCommand(_ => InstallAsync(), _ => !S.IsBusy && S.HasProject);
        OnShown();
    }

    public void OnShown()
    {
        Modules.Clear();
        var st = S.HasProject ? ForgeProjectState.Load(S.CurrentProject!.Dir) : null;
        foreach (var m in ModuleCatalog.All.Where(m => m.Id != ModuleCatalog.Core))
            Modules.Add(new ModuleChoice { Info = m, IsChecked = st?.InstalledModules.Contains(m.Id) == true });
        Report = st is null
            ? (S.HasProject ? Loc.T("Bu proje Forge ile oluşturulmamış: modül eklemek için forge.project.json gerekir.", "Not a Forge project.") : Loc.T("Proje seçilmedi.", "No project selected."))
            : Loc.T("Kurulu: ", "Installed: ") + string.Join(", ", st.InstalledModules);
    }

    private async Task InstallAsync()
    {
        var p = S.RequireProject();
        var wanted = Modules.Where(m => m.IsChecked).Select(m => m.Info.Id).ToList();
        await S.RunAsync(Loc.T("Oyun sistemleri projeye ekleniyor", "Adding game systems"), async ct =>
        {
            var b = await BackupService.CreateAsync(p.Dir, S.Settings.BackupDir, Loc.T("Modül ekleme öncesi otomatik yedek", "Backup before adding modules"), null, ct);
            var rep = new ProjectGenerator(S.Templates).AddModules(p.Dir, wanted);
            S.OnUi(() =>
            {
                Report = Loc.T($"Yedek: {b.ZipPath}\nGüncellenen/eklenen dosyalar ({rep.Written.Count}):\n  ", $"Backup: {b.ZipPath}\nWritten ({rep.Written.Count}):\n  ") + string.Join("\n  ", rep.Written)
                    + (rep.Conflicts.Count > 0 ? Loc.T($"\n\nSİZİN DEĞİŞTİRDİĞİNİZ dosyalar ezilmedi; yanlarına .forge-new önerisi yazıldı ({rep.Conflicts.Count}):\n  ", "\n\nYour modified files were NOT overwritten; .forge-new proposals written:\n  ") + string.Join("\n  ", rep.Conflicts) : "")
                    + Loc.T("\n\nSonraki adım: Derleme Merkezi → C++ Editor derlemesi. Modül, derleme başarılı olana kadar 'çalışıyor' sayılmaz.", "\n\nNext: Build Center → C++ editor build.");
                foreach (var m in Modules) m.IsChecked = rep.Modules.Contains(m.Info.Id);
            });
        });
    }
}

public sealed class CppModuleRow
{
    public required string Name { get; init; }
    public required string Type { get; init; }
    public required string Dependencies { get; init; }
    public required CheckState BuildCs { get; init; }
}

public sealed class CppViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<CppModuleRow> Modules { get; } = new();
    public ObservableCollection<LogIssue> Issues { get; } = new();
    private string _targets = "";
    public string Targets { get => _targets; set => Set(ref _targets, value); }
    public ICommand BuildCommand { get; }
    public ICommand GenerateSlnCommand { get; }
    public ICommand RefreshCommand { get; }

    public CppViewModel()
    {
        BuildCommand = new AsyncCommand(_ => BuildAsync(), _ => !S.IsBusy && S.HasProject);
        GenerateSlnCommand = new AsyncCommand(async _ =>
        {
            var p = S.RequireProject();
            var e = S.RequireEngineFor(p.Dir);
            await S.RunAsync(Loc.T("Visual Studio proje dosyaları üretiliyor", "Generating Visual Studio project files"), async ct =>
            {
                var r = await UnrealBuildTool.GenerateProjectFilesAsync(e, ForgeWorkflow.UProject(p.Dir), S.Console.Add, ct);
                S.OnUi(() => S.Status = r.Success ? Loc.T(".sln oluşturuldu", ".sln generated") : Loc.T($".sln üretimi başarısız (kod {r.ExitCode})", $".sln generation failed ({r.ExitCode})"));
            });
        }, _ => !S.IsBusy && S.HasProject);
        RefreshCommand = new RelayCommand(_ => OnShown());
        OnShown();
    }

    public void OnShown()
    {
        Modules.Clear();
        if (!S.HasProject) return;
        var dir = S.CurrentProject!.Dir;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ForgeWorkflow.UProject(dir)));
            if (doc.RootElement.TryGetProperty("Modules", out var mods))
                foreach (var m in mods.EnumerateArray())
                {
                    var name = m.GetProperty("Name").GetString()!;
                    var buildCs = Path.Combine(dir, "Source", name, name + ".Build.cs");
                    var deps = File.Exists(buildCs)
                        ? string.Join(", ", System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(buildCs), "\"([A-Za-z0-9_]+)\"").Select(x => x.Groups[1].Value).Distinct())
                        : Loc.T("Build.cs yok", "No Build.cs");
                    Modules.Add(new CppModuleRow { Name = name, Type = m.TryGetProperty("Type", out var t) ? t.GetString()! : "?", Dependencies = deps, BuildCs = File.Exists(buildCs) ? CheckState.Ready : CheckState.Error });
                }
            var src = Path.Combine(dir, "Source");
            var targets = Directory.Exists(src) ? Directory.GetFiles(src, "*.Target.cs").Select(Path.GetFileName).ToList() : new();
            Targets = targets.Count == 0 ? Loc.T("Target.cs yok (Blueprint projesi olabilir).", "No Target.cs.") : "Target.cs: " + string.Join(", ", targets);
        }
        catch (Exception ex) { Targets = ex.Message; }
    }

    private async Task BuildAsync()
    {
        var p = S.RequireProject();
        var e = S.RequireEngineFor(p.Dir);
        if (S.System?.CanBuildCpp != true)
            throw new InvalidOperationException(Loc.T("Visual Studio (MSVC) veya Windows SDK bulunamadı. C++ derlenemez; Kontrol Merkezi raporuna bakın.", "Visual Studio (MSVC) or Windows SDK missing."));
        Issues.Clear();
        var lines = new List<string>();
        await S.RunAsync(Loc.T("C++ Editor derlemesi", "C++ editor build"), async ct =>
        {
            var r = await S.Workflow.BuildCppAsync(p.Dir, e, l => { S.Console.Add(l); lock (lines) lines.Add(l); }, ct);
            var issues = LogAnalyzer.Analyze(lines).Where(i => i.Severity == "Hata").Take(200).ToList();
            S.OnUi(() =>
            {
                foreach (var i in issues) Issues.Add(i);
                S.Status = r.Detail;
                if (r.Status != StepStatus.Ready) MessageBox.Show(r.Detail, Loc.T("Derleme başarısız", "Build failed"), MessageBoxButton.OK, MessageBoxImage.Warning);
            });
        });
    }
}

public sealed class BuildViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public Array Configs => Enum.GetValues(typeof(BuildConfig));
    public BuildConfig Config { get; set; } = BuildConfig.Development;
    private string _output = "";
    public string OutputDir { get => _output; set => Set(ref _output, value); }
    public string ProjectVersion { get; set; } = "1.0.0";
    public string PackageName { get; set; } = "";
    public string? IconPath { get; set; }
    public bool Pak { get; set; } = true;
    public bool Clean { get; set; }
    public ObservableCollection<StageRow> Stages { get; } = new();
    public ObservableCollection<string> Checks { get; } = new();
    public ObservableCollection<LogIssue> Issues { get; } = new();
    private string _result = "";
    public string Result { get => _result; set => Set(ref _result, value); }
    private string? _exe;
    private string? _lastArchive;
    public ICommand BrowseCommand { get; }
    public ICommand BrowseIconCommand { get; }
    public ICommand PackageCommand { get; }
    public ICommand OpenOutputCommand { get; }
    public ICommand RunGameCommand { get; }

    public sealed class StageRow : ObservableObject
    {
        public required PackageStage Stage { get; init; }
        public required string Name { get; init; }
        private StepStatus _state = StepStatus.NotChecked;
        public StepStatus State { get => _state; set => Set(ref _state, value); }
    }

    public BuildViewModel()
    {
        BrowseCommand = new RelayCommand(_ => { var d = new OpenFolderDialog(); if (d.ShowDialog() == true) OutputDir = d.FolderName; });
        BrowseIconCommand = new RelayCommand(_ => { var d = new OpenFileDialog { Filter = "Icon (*.ico)|*.ico" }; if (d.ShowDialog() == true) { IconPath = d.FileName; Raise(nameof(IconPath)); } });
        PackageCommand = new AsyncCommand(_ => PackageAsync(), _ => !S.IsBusy && S.HasProject);
        OpenOutputCommand = new RelayCommand(_ => { var d = _lastArchive ?? OutputDir; if (Directory.Exists(d)) Process.Start(new ProcessStartInfo("explorer.exe", d) { UseShellExecute = true }); });
        RunGameCommand = new RelayCommand(_ => { if (_exe is not null && File.Exists(_exe)) Process.Start(new ProcessStartInfo(_exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(_exe)! }); }, _ => _exe is not null);
        ResetStages();
        OnShown();
    }

    private void ResetStages()
    {
        Stages.Clear();
        foreach (var (s, n) in new[] { (PackageStage.Build, Loc.T("Build (C++)", "Build (C++)")), (PackageStage.Cook, "Cook"), (PackageStage.Stage, "Stage"), (PackageStage.Package, "Package"), (PackageStage.Archive, "Archive") })
            Stages.Add(new StageRow { Stage = s, Name = n });
    }

    public void OnShown()
    {
        if (S.HasProject)
        {
            if (string.IsNullOrEmpty(OutputDir) || !OutputDir.Contains(S.CurrentProject!.Name)) OutputDir = Path.Combine(Path.GetDirectoryName(S.CurrentProject!.Dir)!, "Builds", S.CurrentProject!.Name);
            if (PackageName.Length == 0) PackageName = S.CurrentProject!.Name;
        }
    }

    private async Task PackageAsync()
    {
        var p = S.RequireProject();
        var engine = S.RequireEngineFor(p.Dir);
        var up = ForgeWorkflow.UProject(p.Dir);
        var isCpp = Directory.Exists(Path.Combine(p.Dir, "Source"));
        if (isCpp && S.System?.CanBuildCpp != true)
            throw new InvalidOperationException(Loc.T("Bu C++ projesini paketlemek için Visual Studio (MSVC) ve Windows SDK gerekir; bulunamadı.", "Packaging this C++ project needs Visual Studio (MSVC) and Windows SDK."));
        var health = HealthChecker.RunStatic(p.Dir, S.Engines);
        var map = health.FirstOrDefault(h => h.Area == Loc.T("Varsayılan harita", "Default map"));
        if (map?.State == CheckState.Error) throw new InvalidOperationException(map.Message + "\n" + map.Suggestion);

        ApplyPackagingSettings(p.Dir);
        ResetStages(); Checks.Clear(); Issues.Clear(); Result = ""; _exe = null;
        var lines = new List<string>();
        var safeName = string.Concat((PackageName.Length > 0 ? PackageName : p.Name).Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        var archive = Path.Combine(OutputDir, $"{safeName}_{ProjectVersion}_{Config}");
        var opts = new PackageOptions { UProjectPath = up, OutputDir = archive, Config = Config, Pak = Pak, Clean = Clean, IsCppProject = isCpp };
        _lastArchive = archive;
        await S.RunAsync(Loc.T("Windows paketi oluşturuluyor", "Building Windows package"), async ct =>
        {
            var r = await S.Workflow.PackageAsync(opts, engine, stage => S.OnUi(() =>
            {
                foreach (var row in Stages)
                {
                    if (row.Stage < stage && row.State == StepStatus.NotChecked) row.State = StepStatus.Ready;
                    if (row.Stage == stage) row.State = StepStatus.Warning; // sürüyor
                }
                if (stage == PackageStage.Done) foreach (var row in Stages) if (row.State == StepStatus.Warning) row.State = StepStatus.Ready;
                if (stage == PackageStage.Failed) foreach (var row in Stages) if (row.State == StepStatus.Warning) row.State = StepStatus.Error;
                S.Status = "UAT: " + stage;
            }), l => { S.Console.Add(l); lock (lines) lines.Add(l); }, ct);
            var issues = LogAnalyzer.Analyze(lines).Where(i => i.Severity == "Hata").Take(200).ToList();
            S.OnUi(() =>
            {
                foreach (var i in issues) Issues.Add(i);
                if (r.Verification is not null) foreach (var c in r.Verification.Checks) Checks.Add($"{(c.Pass ? "✓" : "✗")} {c.Check}: {c.Detail}");
                if (r.LaunchTest is { } lt) Checks.Add($"{(lt ? "✓" : "✗")} " + Loc.T("Başlangıç testi (25 sn, -nullrhi): ", "Launch test (25 s, -nullrhi): ") + (lt ? Loc.T("oyun açıldı, çökmedi", "started, no crash") : Loc.T("oyun başlatılamadı veya hata koduyla kapandı", "failed or exited with error")));
                _exe = r.Verification?.ExePath;
                Result = r.Status == StepStatus.Ready
                    ? Loc.T($"Paket hazır ve doğrulandı: {r.Detail}", $"Package ready and verified: {r.Detail}")
                    : Loc.T($"Paketleme tamamlanamadı. Aşama: {r.LastStage}. Kod: {r.ExitCode ?? "-"}\n{r.Detail}", $"Packaging failed. Stage: {r.LastStage}. Code: {r.ExitCode ?? "-"}\n{r.Detail}");
            });
        });
    }

    /// <summary>Proje sürümü ve simgesi: DefaultGame.ini ve Build/Windows/Application.ico (Unreal'ın kullandığı konum).</summary>
    private void ApplyPackagingSettings(string projectDir)
    {
        var ini = Path.Combine(projectDir, "Config", "DefaultGame.ini");
        if (File.Exists(ini) && System.Text.RegularExpressions.Regex.IsMatch(ProjectVersion, @"^\d+(\.\d+){0,3}$"))
        {
            var lines = File.ReadAllLines(ini).ToList();
            int i = lines.FindIndex(l => l.StartsWith("ProjectVersion=", StringComparison.OrdinalIgnoreCase));
            if (i >= 0) lines[i] = "ProjectVersion=" + ProjectVersion;
            AtomicFile.WriteAllText(ini, string.Join("\r\n", lines) + "\r\n");
        }
        if (IconPath is not null && File.Exists(IconPath))
        {
            var dest = Path.Combine(projectDir, "Build", "Windows", "Application.ico");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(IconPath, dest, true);
        }
    }
}

public sealed class HealthViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<HealthItem> Items { get; } = new();
    public ObservableCollection<string> EditorFindings { get; } = new();
    public ICommand RunStaticCommand { get; }
    public ICommand RunEditorCommand { get; }
    public ICommand OpenLogCommand { get; }
    public ICommand FixCommand { get; }

    public HealthViewModel()
    {
        FixCommand = new RelayCommand(p =>
        {
            if (p is not HealthItem { FixId: { } fix } item || !S.HasProject) return;
            if (item.FixRisky && MessageBox.Show(Loc.T($"Bu düzeltme projede değişiklik yapar:\n\n{item.Suggestion}\n\nDeğiştirilen dosya önce Saved/Forge/FixBackups altına yedeklenir. Uygulansın mı?", $"This fix changes the project:\n\n{item.Suggestion}\n\nApply?"),
                    Loc.T("Onay gerekli", "Confirmation required"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { S.Status = HealthFixes.Apply(S.CurrentProject!.Dir, fix); }
            catch (Exception ex) { AppServices.ShowError(ex); }
            OnShown();
        });
        RunStaticCommand = new RelayCommand(_ => OnShown());
        RunEditorCommand = new AsyncCommand(_ => RunEditorAsync(), _ => !S.IsBusy && S.HasProject);
        OpenLogCommand = new RelayCommand(p =>
        {
            if (p is HealthItem { LogFile: { } f } && File.Exists(f))
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{f}\"") { UseShellExecute = true });
        });
        OnShown();
    }

    public void OnShown()
    {
        Items.Clear();
        if (!S.HasProject) return;
        foreach (var i in HealthChecker.RunStatic(S.CurrentProject!.Dir, S.Engines)) Items.Add(i);
    }

    private async Task RunEditorAsync()
    {
        var p = S.RequireProject();
        var e = S.RequireEngineFor(p.Dir);
        EditorFindings.Clear();
        await S.RunAsync(Loc.T("Unreal Editor doğrulaması (referanslar, Blueprint, harita yükleme)", "Unreal Editor validation"), async ct =>
        {
            var (report, result) = await S.Workflow.ValidateInEditorAsync(p.Dir, e, S.Console.Add, ct);
            S.OnUi(() =>
            {
                EditorFindings.Add($"{(report.Status == StepStatus.Ready ? "✓" : "✗")} {report.Detail}");
                if (result?["errors"] is JsonArray errs) foreach (var x in errs) EditorFindings.Add("✗ " + x?["message"]);
                if (result?["warnings"] is JsonArray w) foreach (var x in w) EditorFindings.Add("! " + x?["message"]);
                if (result?["maps_tested"] is JsonArray maps) foreach (var x in maps) EditorFindings.Add($"{((bool?)x?["loaded"] == true ? "✓" : "✗")} {Loc.T("Harita", "Map")} {x?["map"]}");
                OnShown();
            });
        });
    }
}
