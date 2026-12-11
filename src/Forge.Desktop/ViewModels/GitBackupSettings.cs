using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Input;
using Forge.Core.Backup;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Git;
using Forge.Core.Projects;
using Forge.Core.Unreal;
using Forge.Core.Updates;
using Forge.Desktop.Infrastructure;
using Microsoft.Win32;

namespace Forge.Desktop.ViewModels;

public sealed class GitViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<GitChange> Changes { get; } = new();
    public ObservableCollection<string> Branches { get; } = new();
    public ObservableCollection<string> Remote { get; } = new();
    private GitStatus? _status;
    public GitStatus? Status { get => _status; set { Set(ref _status, value); Raise(nameof(Summary)); } }
    public string Summary => Status is null ? "" : !Status.IsRepo
        ? Loc.T("Bu proje bir Git deposu değil.", "This project is not a Git repository.")
        : Loc.T($"Dal: {Status.Branch}  ·  Uzak: {Status.Remote ?? "yok"}  ·  ileride {Status.Ahead}, geride {Status.Behind}  ·  {Status.Changes.Count} değişiklik  ·  Git LFS: {(Status.LfsAvailable ? "kurulu" : "YOK")}{(Status.LfsInstalledInRepo ? " (depoda etkin)" : "")}",
                $"Branch: {Status.Branch} · Remote: {Status.Remote ?? "none"} · ahead {Status.Ahead}, behind {Status.Behind} · {Status.Changes.Count} changes · Git LFS: {(Status.LfsAvailable ? "installed" : "MISSING")}");
    public bool GitAvailable => S.System?.GitPath is not null;
    public string CommitMessage { get; set; } = "";
    public string RemoteUrl { get; set; } = "";
    public string NewBranch { get; set; } = "";
    private string? _selectedBranch;
    public string? SelectedBranch { get => _selectedBranch; set => Set(ref _selectedBranch, value); }

    public ICommand RefreshCommand { get; }
    public ICommand InitCommand { get; }
    public ICommand SetRemoteCommand { get; }
    public ICommand CommitCommand { get; }
    public ICommand PushCommand { get; }
    public ICommand PullCommand { get; }
    public ICommand SwitchCommand { get; }
    public ICommand CreateBranchCommand { get; }
    public ICommand ActionsCommand { get; }
    public ICommand ReleasesCommand { get; }
    public ICommand NewRepoCommand { get; }

    private GitService Git => new(S.System?.GitPath ?? throw new InvalidOperationException(Loc.T("Git kurulu değil. https://git-scm.com adresinden kurun.", "Git is not installed.")));

    public GitViewModel()
    {
        RefreshCommand = new AsyncCommand(_ => RefreshAsync(), _ => GitAvailable && S.HasProject);
        InitCommand = new AsyncCommand(async _ => { await Run(Loc.T("git init", "git init"), (g, d, ct) => g.InitAsync(d, ct)); }, _ => GitAvailable && S.HasProject && Status?.IsRepo != true);
        SetRemoteCommand = new AsyncCommand(async _ => { await Run("git remote", (g, d, ct) => g.SetRemoteAsync(d, RemoteUrl.Trim(), ct)); }, _ => GitAvailable && Status?.IsRepo == true);
        CommitCommand = new AsyncCommand(async _ =>
        {
            if (Status?.LfsAvailable == false && Changes.Any(c => c.Path.EndsWith(".uasset") || c.Path.EndsWith(".umap")))
                if (MessageBox.Show(Loc.T("Git LFS kurulu değil; .uasset/.umap dosyaları normal Git nesnesi olarak eklenecek ve depo hızla büyüyecek. Devam?", "Git LFS is missing; binary assets will bloat the repo. Continue?"), "GitHub", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await Run("git commit", (g, d, ct) => g.CommitAsync(d, CommitMessage, null, ct));
        }, _ => GitAvailable && Status?.IsRepo == true && Status.Changes.Count > 0);
        PushCommand = new AsyncCommand(async _ => { await Run("git push", (g, d, ct) => g.PushAsync(d, Status!.Branch, Status.Upstream is null, ct)); }, _ => GitAvailable && Status?.IsRepo == true && Status.Remote is not null);
        PullCommand = new AsyncCommand(async _ => { await Run("git pull --ff-only", (g, d, ct) => g.PullAsync(d, ct)); }, _ => GitAvailable && Status?.Upstream is not null);
        SwitchCommand = new AsyncCommand(async _ => { await Run("git switch", (g, d, ct) => g.CheckoutAsync(d, SelectedBranch!, false, ct)); }, _ => SelectedBranch is not null);
        CreateBranchCommand = new AsyncCommand(async _ => { await Run("git switch -c", (g, d, ct) => g.CheckoutAsync(d, NewBranch.Trim(), true, ct)); }, _ => GitAvailable && Status?.IsRepo == true);
        ActionsCommand = new AsyncCommand(async _ => await GhAsync(true), _ => S.System?.GhPath is not null && S.HasProject);
        ReleasesCommand = new AsyncCommand(async _ => await GhAsync(false), _ => S.System?.GhPath is not null && S.HasProject);
        NewRepoCommand = new RelayCommand(_ => Process.Start(new ProcessStartInfo("https://github.com/new") { UseShellExecute = true }));
    }

    public void OnShown()
    {
        Raise(nameof(GitAvailable));
        if (GitAvailable && S.HasProject && !S.IsBusy) _ = RefreshSafe();
    }

    private async Task RefreshSafe()
    {
        try { await RefreshAsync(); } catch (Exception ex) { S.Status = ex.Message; }
    }

    private async Task RefreshAsync()
    {
        var dir = S.RequireProject().Dir;
        var g = Git;
        var st = await g.StatusAsync(dir);
        var br = st.IsRepo ? await g.BranchesAsync(dir) : new();
        Status = st;
        Changes.Clear(); foreach (var c in st.Changes.Take(2000)) Changes.Add(c);
        Branches.Clear(); foreach (var b in br) Branches.Add(b);
    }

    private async Task Run(string title, Func<GitService, string, CancellationToken, Task<Forge.Core.Processes.ProcessResult>> action)
    {
        var dir = S.RequireProject().Dir;
        Forge.Core.Processes.ProcessResult? r = null;
        await S.RunAsync(title, async ct => { r = await action(Git, dir, ct); foreach (var l in r.Output) S.Console.Add(Redact.Secrets(l)); });
        if (r is { Success: false })
        {
            var text = string.Join("\n", r.Output.TakeLast(15).Select(Redact.Secrets));
            if (text.Contains("rejected") || text.Contains("non-fast-forward"))
                text += Loc.T("\n\nUzak depoda sizde olmayan değişiklikler var. Önce 'Pull' yapın. Forge zorla push (--force) YAPMAZ.", "\n\nRemote has new commits. Pull first. Forge never force-pushes.");
            if (text.Contains("Authentication failed") || text.Contains("could not read Username"))
                text += Loc.T("\n\nKimlik doğrulama gerekli: Git Credential Manager penceresi açılmadıysa bir terminalde 'git push' çalıştırıp GitHub ile oturum açın.", "\n\nAuthentication required: sign in via Git Credential Manager.");
            MessageBox.Show(text, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        await RefreshSafe();
    }

    private async Task GhAsync(bool actions)
    {
        var dir = S.RequireProject().Dir;
        var r = actions ? await GitService.ActionsRunsAsync(S.System!.GhPath, dir) : await GitService.ReleasesAsync(S.System!.GhPath, dir);
        Remote.Clear();
        foreach (var l in r?.Output ?? []) Remote.Add(Redact.Secrets(l));
        if (r is { Success: false }) Remote.Add(Loc.T("gh hatası: 'gh auth login' ile oturum açtınız mı?", "gh error: did you run 'gh auth login'?"));
    }
}

public sealed class BackupsViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<BackupInfo> Backups { get; } = new();
    public string Description { get; set; } = "";
    private string _verify = "";
    public string VerifyResult { get => _verify; set => Set(ref _verify, value); }
    public ICommand CreateCommand { get; }
    public ICommand VerifyCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand RestoreCopyCommand { get; }
    public ICommand OpenFolderCommand { get; }

    public BackupsViewModel()
    {
        CreateCommand = new AsyncCommand(async _ =>
        {
            var p = S.RequireProject();
            await S.RunAsync(Loc.T("Tam yedek alınıyor", "Creating full backup"), async ct =>
            {
                var prog = new Progress<double>(v => { S.Indeterminate = false; S.Progress = v * 100; });
                var b = await BackupService.CreateAsync(p.Dir, S.Settings.BackupDir, Description, prog, ct);
                S.OnUi(() => { p.LastBackupUtc = DateTime.UtcNow; S.Settings.Save(); S.Status = Loc.T("Yedek: ", "Backup: ") + b.ZipPath; OnShown(); });
            });
        }, _ => S.HasProject && !S.IsBusy);
        VerifyCommand = new AsyncCommand(async p =>
        {
            if (p is not BackupInfo b) return;
            List<string> problems = new();
            await S.RunAsync(Loc.T("Yedek doğrulanıyor (SHA-256)", "Verifying backup"), async ct => problems = await BackupService.VerifyAsync(b.ZipPath, ct));
            VerifyResult = problems.Count == 0 ? Loc.T($"✓ {Path.GetFileName(b.ZipPath)}: {b.Manifest.Files.Count} dosyanın tümü sağlam.", $"✓ {b.Manifest.Files.Count} files intact.") : "✗ " + string.Join("\n", problems.Take(30));
        });
        RestoreCommand = new AsyncCommand(async p =>
        {
            if (p is not BackupInfo b) return;
            var target = b.Manifest.SourceDir;
            if (MessageBox.Show(Loc.T($"Yedek şuraya geri yüklenecek:\n{target}\n\nÖnce yedek doğrulanır, mevcut proje için güvenlik yedeği alınır ve mevcut klasör silinmeden kenara taşınır. Devam?",
                $"Restore to:\n{target}\n\nThe backup is verified first, a safety backup is taken and the current folder is moved aside (not deleted). Continue?"), Loc.T("Geri yükle", "Restore"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            await Restore(b, target);
        });
        RestoreCopyCommand = new AsyncCommand(async p =>
        {
            if (p is not BackupInfo b) return;
            var d = new OpenFolderDialog { Title = Loc.T("Kopyanın açılacağı boş üst klasör", "Parent folder for the restored copy") };
            if (d.ShowDialog() != true) return;
            await Restore(b, Path.Combine(d.FolderName, b.Manifest.ProjectName + "_Restored_" + DateTime.Now.ToString("yyyyMMdd_HHmm")));
        });
        OpenFolderCommand = new RelayCommand(_ => { Directory.CreateDirectory(S.Settings.BackupDir); Process.Start(new ProcessStartInfo("explorer.exe", S.Settings.BackupDir) { UseShellExecute = true }); });
        OnShown();
    }

    private async Task Restore(BackupInfo b, string target)
    {
        await S.RunAsync(Loc.T("Geri yükleniyor", "Restoring"), async ct =>
        {
            var (dir, safety) = await BackupService.RestoreAsync(b.ZipPath, target, S.Settings.BackupDir, ct);
            S.OnUi(() =>
            {
                MessageBox.Show(Loc.T($"Geri yüklendi: {dir}", $"Restored: {dir}") + (safety is null ? "" : Loc.T($"\nGüvenlik yedeği: {safety.ZipPath}", $"\nSafety backup: {safety.ZipPath}"))
                    + Loc.T("\n\nNot: Binaries/Intermediate yedeklenmez; C++ projesini yeniden derleyin.", "\n\nNote: Binaries are not backed up; rebuild C++."));
                S.Settings.Register(dir); S.Settings.Save();
                OnShown();
            });
        });
    }

    public void OnShown()
    {
        Backups.Clear();
        var name = S.HasProject ? S.CurrentProject!.Name : null;
        foreach (var b in BackupService.List(S.Settings.BackupDir, name)) Backups.Add(b);
    }
}

public sealed class LogsViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<OperationRecord> Records { get; } = new();
    public ICommand RefreshCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand OpenLogCommand { get; }

    public LogsViewModel()
    {
        RefreshCommand = new RelayCommand(_ => OnShown());
        OpenLogCommand = new RelayCommand(p => { if (p is OperationRecord { LogFile: { } f } && File.Exists(f)) Process.Start(new ProcessStartInfo("notepad.exe", $"\"{f}\"") { UseShellExecute = true }); });
        ExportCommand = new RelayCommand(p =>
        {
            var list = p is System.Collections.IList sel && sel.Count > 0 ? sel.Cast<OperationRecord>().ToList() : Records.Take(20).ToList();
            var d = new SaveFileDialog { Filter = "ZIP|*.zip", FileName = $"forge-rapor-{DateTime.Now:yyyyMMdd-HHmm}.zip" };
            if (d.ShowDialog() != true) return;
            OperationLog.ExportZip(list, d.FileName);
            MessageBox.Show(Loc.T("Rapor dışa aktarıldı. Kullanıcı klasörü yolları ve erişim jetonları maskelendi.", "Report exported. User paths and tokens were masked."));
        });
        OnShown();
    }

    public void OnShown()
    {
        Records.Clear();
        foreach (var r in S.Log.Recent()) Records.Add(r);
    }
}

public sealed class SettingsViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public bool English { get => S.Settings.Language == UiLanguage.English; set { S.Settings.Language = value ? UiLanguage.English : UiLanguage.Turkish; } }
    public string ProjectsDir { get => S.Settings.DefaultProjectsDir; set => S.Settings.DefaultProjectsDir = value; }
    public string BackupDir { get => S.Settings.BackupDir; set => S.Settings.BackupDir = value; }
    public bool AutoBackup { get => S.Settings.AutoBackupBeforeImport; set => S.Settings.AutoBackupBeforeImport = value; }
    public bool CheckUpdates { get => S.Settings.CheckUpdates; set => S.Settings.CheckUpdates = value; }
    public string Version => typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "?";
    private string _update = "";
    public string UpdateStatus { get => _update; set => Set(ref _update, value); }
    private UpdateInfo? _available;
    public ICommand SaveCommand { get; }
    public ICommand BrowseProjectsCommand { get; }
    public ICommand BrowseBackupCommand { get; }
    public ICommand CheckUpdateCommand { get; }
    public ICommand InstallUpdateCommand { get; }

    public SettingsViewModel()
    {
        SaveCommand = new RelayCommand(_ =>
        {
            S.Settings.Save();
            var langChanged = Loc.Current != S.Settings.Language;
            Loc.Current = S.Settings.Language;
            if (langChanged) ((App)Application.Current).ReloadMainWindow("settings");
            else S.Status = Loc.T("Ayarlar kaydedildi.", "Settings saved.");
        });
        BrowseProjectsCommand = new RelayCommand(_ => { var d = new OpenFolderDialog(); if (d.ShowDialog() == true) { ProjectsDir = d.FolderName; Raise(nameof(ProjectsDir)); } });
        BrowseBackupCommand = new RelayCommand(_ => { var d = new OpenFolderDialog(); if (d.ShowDialog() == true) { BackupDir = d.FolderName; Raise(nameof(BackupDir)); } });
        CheckUpdateCommand = new AsyncCommand(async _ =>
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            _available = await new UpdateService(http).CheckAsync(typeof(SettingsViewModel).Assembly.GetName().Version ?? new Version(0, 0, 0), default);
            UpdateStatus = _available is null ? Loc.T("Doğrulanabilir yeni sürüm yok (veya yayın bulunamadı).", "No verifiable newer release.") : Loc.T($"Yeni sürüm: {_available.Version}\n{_available.Notes}", $"New version: {_available.Version}\n{_available.Notes}");
        });
        InstallUpdateCommand = new AsyncCommand(async _ =>
        {
            if (_available is null) return;
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            var dir = Path.Combine(Path.GetTempPath(), "UnrealGameForgeUpdate");
            string? setup = null;
            await S.RunAsync(Loc.T("Güncelleme indiriliyor ve doğrulanıyor", "Downloading and verifying update"), async ct =>
            {
                setup = await new UpdateService(http).DownloadAndVerifyAsync(_available, dir, new Progress<double>(v => { S.Indeterminate = false; S.Progress = v * 100; }), ct);
            });
            if (setup is null) return;
            if (MessageBox.Show(Loc.T("SHA-256 doğrulandı. Kurulum başlatılıp uygulama kapatılsın mı?", "SHA-256 verified. Start installer and close the app?"), "Unreal Game Forge", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true });
                Application.Current.Shutdown();
            }
        }, _ => _available is not null);
    }

    public void OnShown() { }
}
