using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Forge.Core.Domain;
using Forge.Core.Projects;
using Forge.Core.Storage;
using Forge.Core.Unreal;
using Forge.Desktop.Infrastructure;
using Microsoft.Win32;

namespace Forge.Desktop.ViewModels;

public sealed class DashboardViewModel : ObservableObject, IPage
{
    private readonly MainViewModel _main;
    public AppServices S => AppServices.Instance;
    public ObservableCollection<CheckItem> Checks { get; } = new();
    public ICommand RefreshCommand { get; }
    public ICommand GoCommand { get; }

    private string _summary = "";
    public string Summary { get => _summary; set => Set(ref _summary, value); }
    public bool FirstRun => !S.Settings.FirstRunCompleted;
    public IReadOnlyList<GameProfile> Profiles => GameProfiles.All;
    public ICommand SelectProfileCommand { get; }

    public DashboardViewModel(MainViewModel main)
    {
        _main = main;
        RefreshCommand = new AsyncCommand(_ => RefreshAsync());
        GoCommand = new RelayCommand(p => _main.Navigate(p as string ?? "new"));
        SelectProfileCommand = new RelayCommand(p =>
        {
            if (p is GameProfile g) { S.Settings.SelectedProfileId = g.Id; S.Settings.Save(); _main.Navigate("mit"); }
        });
        if (S.System is not null) Fill(S.System);
    }

    public void OnShown() => Raise(nameof(FirstRun));

    public async Task RefreshAsync()
    {
        await S.RunAsync(Loc.T("Sistem inceleniyor", "Inspecting system"), ct =>
        {
            var r = SystemProbe.Run(S.Settings.DefaultProjectsDir, S.Settings.ManualEngineRoots);
            S.OnUi(() =>
            {
                S.System = r;
                S.SelectedEngine = r.Engines.FirstOrDefault(e => e.RootDir == S.Settings.SelectedEngineRoot) ?? r.Engines.FirstOrDefault(e => e.IsSupported && e.HasEditor);
                Fill(r);
                S.Settings.FirstRunCompleted = true;
                S.Settings.Save();
                Raise(nameof(FirstRun));
            });
            return Task.CompletedTask;
        });
    }

    private void Fill(SystemReport r)
    {
        Checks.Clear();
        foreach (var c in r.Items) Checks.Add(c);
        var e = S.SelectedEngine;
        var lines = new List<string>
        {
            "Unreal Engine: " + (e is null ? Loc.T("BULUNAMADI", "NOT FOUND") : Loc.T($"UE {e.Version} bulundu", $"UE {e.Version} found")),
            Loc.T("C++ araç zinciri: ", "C++ toolchain: ") + (r.HasMsvc ? Loc.T("Uygun", "OK") : Loc.T("Eksik", "Missing")),
            "Windows SDK: " + (r.WindowsSdks.Count > 0 ? Loc.T("Bulundu", "Found") : Loc.T("Eksik", "Missing")),
            Loc.T("Editor otomasyonu: ", "Editor automation: ") + (e?.HasEditorCmd == true ? Loc.T("Kullanılabilir", "Available") : Loc.T("Kullanılamaz", "Unavailable")),
            Loc.T("Paketleme: ", "Packaging: ") + (e?.HasUat == true && r.CanBuildCpp ? Loc.T("Hazır", "Ready") : Loc.T("Hazır değil (motor/UAT veya Visual Studio eksik)", "Not ready")),
        };
        Summary = string.Join(Environment.NewLine, lines);
    }
}

public sealed class ProjectCard : ObservableObject
{
    public required ProjectEntry Entry { get; init; }
    public string Title => Entry.DisplayName;
    public string Genre => GameCatalog.FindGenre(Entry.GenreId)?.Name ?? Loc.T("Forge dışı proje", "Non-Forge project");
    public string Dir => Entry.Dir;
    public bool Exists => Directory.Exists(Entry.Dir);
    public ForgeProjectState? State { get; init; }
    public string Engine => State?.EngineAssociation ?? "?";
    public string LastOpened => Entry.LastOpenedUtc?.ToLocalTime().ToString("g") ?? "—";
    public string LastBackup => Entry.LastBackupUtc?.ToLocalTime().ToString("g") ?? Loc.T("Hiç", "Never");
    public StepStatus BuildState => State?.CppBuild ?? StepStatus.NotChecked;
    public StepStatus PackageState => State?.Package ?? StepStatus.NotChecked;
    public string LastError => State?.LastError ?? "—";
    public string Modules => State is null ? "—" : string.Join(", ", State.InstalledModules.Select(m => ModuleCatalog.Find(m)?.Name ?? m));
    private string _size = "…";
    public string Size { get => _size; set => Set(ref _size, value); }
}

public sealed class ProjectsViewModel : ObservableObject, IPage
{
    private readonly MainViewModel _main;
    public AppServices S => AppServices.Instance;
    public ObservableCollection<ProjectCard> Projects { get; } = new();
    private ProjectCard? _selected;
    public ProjectCard? Selected { get => _selected; set => Set(ref _selected, value); }

    public ICommand OpenExistingCommand { get; }
    public ICommand SelectCommand { get; }
    public ICommand OpenInEditorCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand RemoveCommand { get; }

    public ProjectsViewModel(MainViewModel main)
    {
        _main = main;
        OpenExistingCommand = new RelayCommand(_ => OpenExisting());
        SelectCommand = new RelayCommand(p => { if (p is ProjectCard c) MakeCurrent(c); });
        OpenInEditorCommand = new RelayCommand(p => { if (p is ProjectCard c) OpenInEditor(c); });
        OpenFolderCommand = new RelayCommand(p => { if (p is ProjectCard c && c.Exists) Process.Start(new ProcessStartInfo("explorer.exe", c.Dir) { UseShellExecute = true }); });
        RemoveCommand = new RelayCommand(p =>
        {
            if (p is not ProjectCard c) return;
            if (MessageBox.Show(Loc.T("Proje yalnızca listeden kaldırılır; dosyalar SİLİNMEZ. Devam?", "The project is only removed from the list; files are NOT deleted. Continue?"), "Unreal Game Forge", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            S.Settings.Projects.Remove(c.Entry);
            S.Settings.Save();
            if (S.CurrentProject == c.Entry) S.CurrentProject = null;
            Load();
        });
        Load();
    }

    public void OnShown() => Load();

    public void Load()
    {
        Projects.Clear();
        foreach (var e in S.Settings.Projects.OrderByDescending(p => p.LastOpenedUtc))
        {
            ForgeProjectState? st = null;
            try { st = Directory.Exists(e.Dir) ? ForgeProjectState.Load(e.Dir) : null; } catch (Exception) { }
            var card = new ProjectCard { Entry = e, State = st };
            Projects.Add(card);
            _ = Task.Run(() =>
            {
                long size = 0;
                try
                {
                    if (Directory.Exists(e.Dir))
                        size = Directory.EnumerateFiles(e.Dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(f => { try { return new FileInfo(f).Length; } catch (IOException) { return 0L; } });
                }
                catch (Exception) { }
                S.OnUi(() => card.Size = card.Exists ? BytesToText.Format(size) : Loc.T("Klasör yok!", "Folder missing!"));
            });
        }
    }

    private void OpenExisting()
    {
        var dlg = new OpenFileDialog { Filter = "Unreal Project (*.uproject)|*.uproject", Title = Loc.T("Unreal projesi seç", "Select an Unreal project") };
        if (dlg.ShowDialog() != true) return;
        var entry = S.Settings.Register(Path.GetDirectoryName(dlg.FileName)!);
        S.Settings.Save();
        var recovered = Forge.Core.Import.TransactionalImporter.RecoverInterrupted(entry.Dir);
        if (recovered.Count > 0) MessageBox.Show(Loc.T($"{recovered.Count} yarım kalmış aktarım geri alındı.", $"{recovered.Count} interrupted imports rolled back."));
        S.CurrentProject = entry;
        Load();
    }

    public void MakeCurrent(ProjectCard c)
    {
        if (!c.Exists) { MessageBox.Show(Loc.T("Proje klasörü bulunamadı: ", "Project folder not found: ") + c.Dir); return; }
        S.Settings.Register(c.Dir);
        S.Settings.Save();
        S.CurrentProject = c.Entry;
        S.Status = Loc.T("Etkin proje: ", "Active project: ") + c.Title;
    }

    private void OpenInEditor(ProjectCard c)
    {
        try
        {
            MakeCurrent(c);
            var engine = S.RequireEngineFor(c.Dir);
            if (!engine.HasEditor) throw new FileNotFoundException(engine.EditorExe);
            var up = ForgeWorkflow.UProject(c.Dir);
            var psi = new ProcessStartInfo(engine.EditorExe) { UseShellExecute = false };
            psi.ArgumentList.Add(up);
            Process.Start(psi);
            S.Status = Loc.T("Unreal Editor başlatıldı: ", "Unreal Editor started: ") + c.Title;
        }
        catch (Exception ex) { AppServices.ShowError(ex); }
    }
}
