using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Forge.Core.Domain;
using Forge.Core.Git;
using Forge.Core.Projects;
using Forge.Desktop.Infrastructure;
using Microsoft.Win32;

namespace Forge.Desktop.ViewModels;

/// <summary>
/// MİT Projesi: hazır profil, mevcut projenin taranması (Kurulu/Eksik/Uyumsuz/Test edilmedi/Hatalı),
/// yeni proje oluşturma, onaylı prototip geri yükleme ve Unreal işlemleri.
/// </summary>
public sealed class MitProjectViewModel : ObservableObject, IPage
{
    private readonly MainViewModel _main;
    public AppServices S => AppServices.Instance;
    public GameProfile Profile { get; } = GameProfiles.Find(GameProfiles.MitId)!;
    public string Characters => string.Join(" · ", Profile.Manifest.Characters);
    public string Environments => string.Join(" · ", Profile.Environments);
    public string MechanicsText => string.Join(" · ", Profile.Mechanics.Select(m => m.Name));
    public ObservableCollection<FeatureScan> Results { get; } = new();

    private string _dir;
    public string ProjectDir { get => _dir; set { if (Set(ref _dir, value)) { S.Settings.MitProjectDir = value; S.Settings.Save(); Raise(nameof(Exists)); } } }
    public bool Exists => Directory.Exists(ProjectDir) && Directory.GetFiles(ProjectDir, "*.uproject").Length > 0;
    private string _summary = "";
    public string Summary { get => _summary; set => Set(ref _summary, value); }

    public ICommand ScanCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand UseProjectCommand { get; }
    public ICommand CreateCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand OpenEditorCommand { get; }
    public ICommand BuildCommand { get; }
    public ICommand CreateMapCommand { get; }
    public ICommand ValidateCommand { get; }
    public ICommand GoCommand { get; }

    public MitProjectViewModel(MainViewModel main)
    {
        _main = main;
        _dir = string.IsNullOrWhiteSpace(S.Settings.MitProjectDir) ? Profile.DefaultProjectDir : S.Settings.MitProjectDir;
        ScanCommand = new RelayCommand(_ => Scan());
        BrowseCommand = new RelayCommand(_ => { var d = new OpenFolderDialog { Title = Loc.T("MİT proje klasörü", "MİT project folder") }; if (d.ShowDialog() == true) { ProjectDir = d.FolderName; Scan(); } });
        UseProjectCommand = new RelayCommand(_ => UseProject(), _ => Exists);
        CreateCommand = new AsyncCommand(_ => CreateAsync(), _ => !S.IsBusy && !Directory.Exists(ProjectDir));
        RestoreCommand = new AsyncCommand(_ => RestoreAsync(), _ => !S.IsBusy && !Exists && S.System?.GitPath is not null);
        OpenEditorCommand = new RelayCommand(_ => OpenEditor(), _ => Exists);
        BuildCommand = new AsyncCommand(async _ =>
        {
            UseProject();
            var e = S.RequireEngineFor(ProjectDir);
            if (S.System?.CanBuildCpp != true) throw new InvalidOperationException(Loc.T("Visual Studio (MSVC) veya Windows SDK bulunamadı.", "Visual Studio (MSVC) or Windows SDK missing."));
            await S.RunAsync(Loc.T("MİT: C++ derlemesi", "MİT: C++ build"), async ct =>
            {
                var r = await S.Workflow.BuildCppAsync(ProjectDir, e, S.Console.Add, ct);
                S.OnUi(() => { S.Status = r.Detail; Scan(); });
            });
        }, _ => !S.IsBusy && Exists);
        CreateMapCommand = new AsyncCommand(async _ =>
        {
            UseProject();
            var map = Profile.Manifest.DefaultMapName;
            if (File.Exists(Path.Combine(ProjectDir, "Content", "Maps", map + ".umap")))
            {
                MessageBox.Show(Loc.T($"{map} haritası zaten var. Mevcut harita onayınız olmadan değiştirilmez.", $"{map} already exists and will not be modified."));
                return;
            }
            if (MessageBox.Show(Loc.T($"/Game/Maps/{map} gri kutu şehir başlangıç haritası Unreal Editor ile oluşturulsun mu?\n\nBu gerçek İstanbul modeli DEĞİLDİR; küplerden oluşan bir yerleşim taslağıdır.",
                $"Create /Game/Maps/{map} grey-box city starter map via Unreal Editor?\n\nThis is NOT a real Istanbul model."), "MİT", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var e = S.RequireEngineFor(ProjectDir);
            await S.RunAsync(Loc.T("MİT: IlkIz haritası oluşturuluyor", "MİT: creating IlkIz map"), async ct =>
            {
                var r = await S.Workflow.CreateMapAsync(ProjectDir, e, "city-blockout", map, true, S.Console.Add, ct);
                S.OnUi(() => { S.Status = r.Detail; Scan(); if (r.Status != StepStatus.Ready) MessageBox.Show(r.Detail, "MİT", MessageBoxButton.OK, MessageBoxImage.Warning); });
            });
        }, _ => !S.IsBusy && Exists);
        ValidateCommand = new AsyncCommand(async _ =>
        {
            UseProject();
            var e = S.RequireEngineFor(ProjectDir);
            await S.RunAsync(Loc.T("MİT: Editor doğrulaması", "MİT: editor validation"), async ct =>
            {
                var (r, _) = await S.Workflow.ValidateInEditorAsync(ProjectDir, e, S.Console.Add, ct);
                S.OnUi(() => { S.Status = r.Detail; Scan(); });
            });
        }, _ => !S.IsBusy && Exists);
        GoCommand = new RelayCommand(p => { UseProject(); _main.Navigate(p as string ?? "build"); }, _ => Exists);
        Scan();
    }

    public void OnShown() => Scan();

    private void Scan()
    {
        Results.Clear();
        foreach (var r in ProfileScanner.Scan(ProjectDir, Profile, S.Engines)) Results.Add(r);
        Raise(nameof(Exists));
        int ok = Results.Count(r => r.Status == FeatureStatus.Installed), missing = Results.Count(r => r.Status == FeatureStatus.Missing);
        Summary = !Directory.Exists(ProjectDir)
            ? Loc.T($"{ProjectDir} klasörü bu bilgisayarda YOK. Yeni MİT projesi oluşturabilir veya onaylayarak eski İlk İz prototipini GitHub geçmişinden geri yükleyebilirsiniz.", $"{ProjectDir} does NOT exist.")
            : Loc.T($"{Results.Count} denetim · {ok} Kurulu · {missing} Eksik · {Results.Count(r => r.Status == FeatureStatus.NotTested)} Test edilmedi · {Results.Count(r => r.Status is FeatureStatus.Broken or FeatureStatus.Incompatible)} Hatalı/Uyumsuz",
                    $"{Results.Count} checks · {ok} installed · {missing} missing");
    }

    private void UseProject()
    {
        if (!Exists) throw new InvalidOperationException(Loc.T("MİT projesi bulunamadı.", "MİT project not found."));
        var e = S.Settings.Register(ProjectDir);
        S.Settings.Save();
        S.CurrentProject = e;
    }

    private void OpenEditor()
    {
        UseProject();
        var engine = S.RequireEngineFor(ProjectDir);
        var psi = new ProcessStartInfo(engine.EditorExe) { UseShellExecute = false };
        psi.ArgumentList.Add(ForgeWorkflow.UProject(ProjectDir));
        Process.Start(psi);
        S.Status = Loc.T("Unreal Editor başlatıldı: MİT", "Unreal Editor started: MİT");
    }

    private async Task CreateAsync()
    {
        var parent = Path.GetDirectoryName(Path.GetFullPath(ProjectDir))!;
        var folder = Path.GetFileName(Path.GetFullPath(ProjectDir));
        var engine = S.SelectedEngine;
        if (MessageBox.Show(Loc.T($"Yeni MİT — Gölge Hattı projesi oluşturulacak:\n{ProjectDir}\n\nUnreal modül adı: MIT · Motor: {(engine is null ? "UE 5.9 (kurulu değil)" : "UE " + engine.Version)}\nSistemler: {string.Join(", ", Profile.Manifest.Modules)}\n\nDevam edilsin mi?",
            $"Create a new MİT project at {ProjectDir}?"), "MİT", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await S.RunAsync(Loc.T("MİT projesi oluşturuluyor", "Creating MİT project"), _ =>
        {
            var r = new ProjectGenerator(S.Templates).Generate(GameProfiles.MitManifest(), parent, engine?.Association ?? "5.9", null, folder);
            S.OnUi(() => { S.Status = Loc.T($"Oluşturuldu: {r.ProjectDir} ({r.Files.Count} dosya). Sonraki adım: C++ derle, sonra IlkIz haritasını oluştur.", $"Created {r.ProjectDir}."); UseProject(); Scan(); });
            return Task.CompletedTask;
        });
    }

    private async Task RestoreAsync()
    {
        var c = ProfileScanner.PrototypeCommit;
        if (MessageBox.Show(Loc.T(
                $"Eski 'MİT · İlk İz' prototipi GitHub geçmişinden geri yüklensin mi?\n\nKaynak: MIT-ADALET, commit {c[..7]} (sonraki commit dosyaları silmişti)\nHedef: {ProjectDir}\n\n• Depo geçmişi DEĞİŞTİRİLMEZ, push yapılmaz.\n• Hedef klasör boş/olmayan olmalı; mevcut dosyaların üzerine yazılmaz.\n• Prototipte IlkIz.umap, MitGame.cpp/.h ve yapılandırma dosyaları bulunur.",
                $"Restore the old 'MİT · İlk İz' prototype from commit {c[..7]} into {ProjectDir}? Git history is not changed."),
                Loc.T("Onay gerekli", "Confirmation required"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await S.RunAsync(Loc.T("Prototip geri yükleniyor", "Restoring prototype"), async ct =>
        {
            var files = await PrototypeRestore.RestoreAsync(S.System!.GitPath!, ProfileScanner.PrototypeRepo, c, ProjectDir, S.Console.Add, ct);
            S.OnUi(() => { S.Status = Loc.T($"{files.Count} dosya geri yüklendi: {ProjectDir}", $"{files.Count} files restored."); UseProject(); Scan(); });
        });
    }
}
