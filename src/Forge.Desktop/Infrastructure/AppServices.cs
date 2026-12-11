using System.Windows;
using Forge.Core.Diagnostics;
using Forge.Core.Domain;
using Forge.Core.Projects;
using Forge.Core.Storage;
using Forge.Core.Templates;
using Forge.Core.Unreal;

namespace Forge.Desktop.Infrastructure;

/// <summary>Uygulama genelindeki servisler ve ortak durum (meşgul göstergesi, iptal, seçili motor/proje).</summary>
public sealed class AppServices : ObservableObject
{
    public static AppServices Instance { get; private set; } = null!;

    public AppSettings Settings { get; }
    public OperationLog Log { get; }
    public TemplateLibrary Templates { get; }
    public ForgeWorkflow Workflow { get; }
    public LogConsole Console { get; } = new();

    private SystemReport? _system;
    public SystemReport? System { get => _system; set { if (Set(ref _system, value)) Raise(nameof(Engines)); } }
    public IReadOnlyList<EngineInstallation> Engines => System?.Engines ?? (IReadOnlyList<EngineInstallation>)Array.Empty<EngineInstallation>();

    private EngineInstallation? _engine;
    public EngineInstallation? SelectedEngine
    {
        get => _engine;
        set
        {
            if (Set(ref _engine, value))
            {
                Settings.SelectedEngineRoot = value?.RootDir;
                Settings.Save();
            }
        }
    }

    private ProjectEntry? _project;
    /// <summary>Aktarım, derleme, sağlık vb. sayfaların üzerinde çalıştığı proje.</summary>
    public ProjectEntry? CurrentProject { get => _project; set { if (Set(ref _project, value)) { Raise(nameof(HasProject)); Raise(nameof(ProjectList)); } } }
    public List<ProjectEntry> ProjectList => Settings.Projects.Where(p => Directory.Exists(p.Dir)).OrderByDescending(p => p.LastOpenedUtc).ToList();
    public void RefreshProjectList() => Raise(nameof(ProjectList));
    public bool HasProject => CurrentProject is not null && Directory.Exists(CurrentProject.Dir);

    private bool _busy;
    public bool IsBusy { get => _busy; private set => Set(ref _busy, value); }
    private string _status = "";
    public string Status { get => _status; set => Set(ref _status, value); }
    private double _progress;
    public double Progress { get => _progress; set => Set(ref _progress, value); }
    private bool _indeterminate;
    public bool Indeterminate { get => _indeterminate; set => Set(ref _indeterminate, value); }

    private CancellationTokenSource? _cts;

    private AppServices(AppSettings settings)
    {
        Settings = settings;
        Log = new OperationLog();
        Templates = TemplateLibrary.FromAppDirectory();
        Workflow = new ForgeWorkflow(Templates, Log);
    }

    public static void Initialize(AppSettings settings) => Instance = new AppServices(settings);

    /// <summary>Uzun bir işlemi çalıştırır: arayüz donmaz, iptal edilebilir, tek seferde bir işlem.</summary>
    public async Task RunAsync(string title, Func<CancellationToken, Task> work)
    {
        if (IsBusy) { MessageBox.Show(Loc.T("Başka bir işlem sürüyor. Bitmesini bekleyin veya iptal edin.", "Another operation is running."), "Unreal Game Forge"); return; }
        _cts = new CancellationTokenSource();
        IsBusy = true;
        Indeterminate = true;
        Progress = 0;
        Status = title + "…";
        Console.Add($"── {DateTime.Now:T} {title} ──");
        try
        {
            await Task.Run(() => work(_cts.Token));
            if (Status == title + "…") Status = title + Loc.T(": tamamlandı", ": done");
        }
        finally
        {
            IsBusy = false;
            Indeterminate = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    public void Cancel() => _cts?.Cancel();

    public void OnUi(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d is null || d.CheckAccess()) a(); else d.Invoke(a);
    }

    public EngineInstallation RequireEngine()
    {
        var e = SelectedEngine ?? Engines.FirstOrDefault(x => x.IsSupported);
        if (e is null) throw new InvalidOperationException(Loc.T("Kurulu ve desteklenen bir Unreal Engine 5 bulunamadı. 'Unreal Engine Yönetimi' sayfasına bakın.", "No supported Unreal Engine 5 found."));
        if (!e.HasEditorCmd) throw new InvalidOperationException(Loc.T($"Seçili motorda UnrealEditor-Cmd.exe yok: {e.RootDir}", $"UnrealEditor-Cmd.exe missing: {e.RootDir}"));
        return e;
    }

    public EngineInstallation RequireEngineFor(string projectDir)
    {
        var st = ForgeProjectState.Load(projectDir);
        if (st is not null && EngineDiscovery.Match(Engines, st.EngineAssociation) is { } match) return match;
        return RequireEngine();
    }

    public ProjectEntry RequireProject() =>
        HasProject ? CurrentProject! : throw new InvalidOperationException(Loc.T("Önce 'Oyun Projelerim' sayfasından bir proje seçin.", "Select a project in 'My Projects' first."));

    public static void ShowError(Exception ex)
    {
        Instance.Status = Loc.T("Hata: ", "Error: ") + ex.Message;
        Instance.Console.Add("HATA: " + ex);
        MessageBox.Show(ex.Message, Loc.T("Unreal Game Forge — Hata", "Unreal Game Forge — Error"), MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
