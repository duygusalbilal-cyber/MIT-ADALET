using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Forge.Core.Domain;
using Forge.Core.Projects;
using Forge.Core.Text;
using Forge.Core.Unreal;
using Forge.Desktop.Infrastructure;
using Microsoft.Win32;

namespace Forge.Desktop.ViewModels;

public sealed class ModuleChoice : ObservableObject
{
    public required ModuleInfo Info { get; init; }
    public string Name => Info.Name;
    public string Note => Info.Note;
    public bool IsAvailable => Info.Support != SupportLevel.NotImplemented;
    public string Badge => Info.Support switch
    {
        SupportLevel.Implemented => Loc.T("uygulandı", "implemented"),
        SupportLevel.Experimental => Loc.T("deneysel", "experimental"),
        _ => Loc.T("bu sürümde yok", "not in this version"),
    };
    private bool _checked;
    public bool IsChecked { get => _checked; set => Set(ref _checked, value && IsAvailable); }
}

public sealed class NewGameViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    public AppServices S => AppServices.Instance;

    public IReadOnlyList<GenreInfo> Genres => GameCatalog.Genres;
    public IReadOnlyList<TemplateInfo> Templates => GameCatalog.Templates;
    public IReadOnlyList<MapLayoutInfo> MapLayouts => GameCatalog.MapLayouts.Where(m => m.Support != SupportLevel.NotImplemented).ToList();
    public ObservableCollection<ModuleChoice> Modules { get; } = new(ModuleCatalog.All.Where(m => m.Id != ModuleCatalog.Core).Select(m => new ModuleChoice { Info = m }));
    public ObservableCollection<IdeaFinding> Findings { get; } = new();
    public ObservableCollection<StepReport> Steps { get; } = new();
    public string[] Languages { get; } = ["tr", "en", "de", "fr", "es", "ar", "ru", "ja", "zh"];
    public Array GraphicsLevels => Enum.GetValues(typeof(GraphicsTarget));
    public Array PlayerModes => Enum.GetValues(typeof(PlayerMode));

    private string _name = "";
    public string DisplayName { get => _name; set { if (Set(ref _name, value)) Raise(nameof(ProjectNamePreview)); } }
    public string ProjectNamePreview => string.IsNullOrWhiteSpace(DisplayName) ? "" : Loc.T("Unreal proje adı: ", "Unreal project name: ") + ProjectNameNormalizer.Normalize(DisplayName);

    private GenreInfo? _genre = GameCatalog.FindGenre("custom");
    public GenreInfo? Genre
    {
        get => _genre;
        set
        {
            if (!Set(ref _genre, value) || value is null) return;
            Template = GameCatalog.FindTemplate(value.TemplateId);
            foreach (var m in Modules) m.IsChecked = value.SuggestedModules.Contains(m.Info.Id) || (Template?.DefaultModules.Contains(m.Info.Id) ?? false);
            Raise(nameof(GenreNote));
        }
    }
    public string GenreNote => Genre?.Note ?? "";

    private TemplateInfo? _template = GameCatalog.FindTemplate("third-person");
    public TemplateInfo? Template
    {
        get => _template;
        set
        {
            if (!Set(ref _template, value) || value is null) return;
            FirstPerson = value.Camera == CameraMode.FirstPerson;
            MapLayout = GameCatalog.FindMap(value.DefaultMap);
        }
    }

    public string Description { get; set; } = "";
    public string Country { get; set; } = "Türkiye";
    public string Region { get; set; } = "";
    public bool OpenWorld { get; set; }
    public PlayerMode Players { get; set; } = PlayerMode.SinglePlayer;
    private bool _fp;
    public bool FirstPerson { get => _fp; set => Set(ref _fp, value); }
    public string MainCharacterType { get; set; } = "";
    public int CharacterCount { get; set; } = 1;
    public string VoiceLanguage { get; set; } = "tr";
    public string SubtitleLanguages { get; set; } = "tr, en";
    public GraphicsTarget Graphics { get; set; } = GraphicsTarget.High;
    private MapLayoutInfo? _map = GameCatalog.FindMap("test-arena");
    public MapLayoutInfo? MapLayout { get => _map; set => Set(ref _map, value); }
    public string Idea { get; set; } = "";
    private string _parentDir;
    public string ParentDir { get => _parentDir; set => Set(ref _parentDir, value); }
    public bool BuildAfterCreate { get; set; } = true;
    public bool CreateMapAfterBuild { get; set; } = true;
    private readonly List<string> _extraRequirements = new();

    public ICommand AnalyzeCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand ImportManifestCommand { get; }
    public ICommand ExportManifestCommand { get; }
    public ICommand CreateCommand { get; }
    public ICommand LoadMitCommand { get; }
    /// <summary>Profilden gelen ve formda gösterilmeyen alanlar (karakterler, bölüm, harita adı, proje adı...).</summary>
    private GameManifest? _profileBase;

    public NewGameViewModel(MainViewModel main)
    {
        _main = main;
        _parentDir = S.Settings.DefaultProjectsDir;
        AnalyzeCommand = new RelayCommand(_ => Analyze());
        BrowseCommand = new RelayCommand(_ =>
        {
            var d = new OpenFolderDialog { Title = Loc.T("Projelerin oluşturulacağı klasör", "Parent folder for projects") };
            if (d.ShowDialog() == true) ParentDir = d.FolderName;
        });
        ImportManifestCommand = new RelayCommand(_ => ImportManifest());
        ExportManifestCommand = new RelayCommand(_ =>
        {
            var d = new SaveFileDialog { Filter = "JSON|*.json", FileName = ProjectNameNormalizer.Normalize(DisplayName) + ".forge.json" };
            if (d.ShowDialog() == true) File.WriteAllText(d.FileName, BuildManifest().ToJson());
        });
        CreateCommand = new AsyncCommand(_ => CreateAsync(), _ => !S.IsBusy && !string.IsNullOrWhiteSpace(DisplayName));
        LoadMitCommand = new RelayCommand(_ => ApplyManifest(GameProfiles.MitManifest()));
    }

    private void Analyze()
    {
        var a = IdeaAnalyzer.Analyze(Idea + " " + Description);
        Findings.Clear();
        foreach (var f in a.Findings) Findings.Add(f);
        if (a.Findings.Count == 0) { MessageBox.Show(Loc.T("Metinde tanınan bir özellik bulunamadı. Seçenekleri elle belirleyin.", "No known features recognized. Set options manually.")); return; }
        if (a.GenreId is not null && Genre?.Id == "custom") Genre = GameCatalog.FindGenre(a.GenreId);
        if (a.Camera is { } cam) FirstPerson = cam == CameraMode.FirstPerson;
        if (a.OpenWorld == true) { OpenWorld = true; MapLayout = GameCatalog.FindMap("open-world"); Raise(nameof(OpenWorld)); }
        if (a.Multiplayer == true) { Players = PlayerMode.Multiplayer; Raise(nameof(Players)); }
        foreach (var m in Modules) if (a.SuggestedModules.Contains(m.Info.Id)) m.IsChecked = true;
        _extraRequirements.Clear();
        _extraRequirements.AddRange(a.Requirements);
    }

    private void ImportManifest()
    {
        var d = new OpenFileDialog { Filter = "Forge manifest (*.json)|*.json" };
        if (d.ShowDialog() != true) return;
        try
        {
            ApplyManifest(GameManifest.FromJson(File.ReadAllText(d.FileName)));
        }
        catch (Exception ex) { AppServices.ShowError(ex); }
    }

    private void ApplyManifest(GameManifest m)
    {
        // Sıra önemli: tür ve şablon seçimi modül/kamera/harita varsayılanlarını değiştirir; profil değerleri en son uygulanır.
        Genre = GameCatalog.FindGenre(m.GenreId);
        Template = GameCatalog.FindTemplate(m.TemplateId);
        _profileBase = m;
        DisplayName = m.DisplayName; Description = m.Description; Country = m.Country; Region = m.Region; OpenWorld = m.OpenWorld;
        Players = m.Players; FirstPerson = m.Camera == CameraMode.FirstPerson; MainCharacterType = m.MainCharacterType; CharacterCount = m.CharacterCount;
        VoiceLanguage = m.VoiceLanguage; SubtitleLanguages = string.Join(", ", m.SubtitleLanguages); Graphics = m.Graphics;
        MapLayout = GameCatalog.FindMap(m.MapLayout) ?? MapLayout;
        foreach (var c in Modules) c.IsChecked = m.Modules.Contains(c.Info.Id);
        _extraRequirements.Clear(); _extraRequirements.AddRange(m.Requirements);
        if (string.IsNullOrWhiteSpace(Idea) && m.Mechanics.Count > 0)
            Idea = Loc.T("Hedef mekanikler: ", "Target mechanics: ") + string.Join(", ", m.Mechanics) + "\n" + Loc.T("Ortamlar: ", "Environments: ") + string.Join(", ", m.Environments);
        foreach (var p in new[] { nameof(Description), nameof(Country), nameof(Region), nameof(OpenWorld), nameof(Players), nameof(MainCharacterType), nameof(CharacterCount), nameof(VoiceLanguage), nameof(SubtitleLanguages), nameof(Graphics), nameof(Idea) }) Raise(p);
    }

    public GameManifest BuildManifest() => new()
    {
        DisplayName = DisplayName.Trim(),
        GenreId = Genre?.Id ?? "custom",
        TemplateId = Template?.Id ?? "third-person",
        Description = Description,
        Country = Country, Region = Region, OpenWorld = OpenWorld, Players = Players,
        Camera = FirstPerson ? CameraMode.FirstPerson : CameraMode.ThirdPerson,
        MainCharacterType = MainCharacterType, CharacterCount = CharacterCount,
        MapLayout = MapLayout?.Id ?? "test-arena",
        VoiceLanguage = VoiceLanguage,
        SubtitleLanguages = SubtitleLanguages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
        Graphics = Graphics,
        EngineVersion = S.SelectedEngine?.Version.ToString() ?? "",
        Modules = Modules.Where(m => m.IsChecked).Select(m => m.Info.Id).ToList(),
        Requirements = _extraRequirements.Concat(string.IsNullOrWhiteSpace(Idea) ? Array.Empty<string>() : new[] { Loc.T("Kullanıcı fikri: ", "User idea: ") + Idea.Trim() }).ToList(),
        ProjectName = _profileBase is not null && _profileBase.DisplayName == DisplayName.Trim() ? _profileBase.ProjectName : "",
        ProfileId = _profileBase?.ProfileId ?? "",
        Episode = _profileBase?.Episode ?? "",
        DefaultMapName = _profileBase?.DefaultMapName ?? "Main",
        GameLanguage = _profileBase?.GameLanguage ?? VoiceLanguage,
        EpisodeBased = _profileBase?.EpisodeBased ?? false,
        Characters = _profileBase?.Characters ?? new(),
        Mechanics = _profileBase?.Mechanics ?? new(),
        Environments = _profileBase?.Environments ?? new(),
    };

    private async Task CreateAsync()
    {
        var manifest = BuildManifest();
        var errors = manifest.Validate();
        if (errors.Count > 0) { MessageBox.Show(string.Join("\n", errors)); return; }
        var engine = S.SelectedEngine;
        var association = engine?.Association;
        if (association is null)
        {
            if (MessageBox.Show(Loc.T("Kurulu motor seçili değil. Proje UE 5.9 için yapılandırılsın mı? (Derleme ve harita oluşturma atlanır.)", "No engine selected. Configure for UE 5.9? (Build and map steps skipped.)"), "Unreal Game Forge", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            association = "5.9";
        }
        string? projectName = null;
        var baseName = string.IsNullOrWhiteSpace(manifest.ProjectName) ? ProjectNameNormalizer.Normalize(manifest.DisplayName) : manifest.ProjectName;
        var target = Path.Combine(ParentDir, baseName);
        if (Directory.Exists(target))
        {
            // Klasör çakışması: mevcut klasöre dokunulmaz, kullanıcıya yeni ad sorulur.
            int n = 2;
            string alt;
            do { alt = (baseName.Length > 18 ? baseName[..18] : baseName) + n; n++; } while (Directory.Exists(Path.Combine(ParentDir, alt)));
            var res = MessageBox.Show(Loc.T($"'{target}' zaten var. Mevcut klasöre dokunulmaz.\n\n'{alt}' adıyla oluşturulsun mu?", $"'{target}' exists and will not be touched.\n\nCreate as '{alt}'?"), "Unreal Game Forge", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes) return;
            projectName = alt;
        }

        Steps.Clear();
        await S.RunAsync(Loc.T("Oyun projesi oluşturuluyor", "Creating game project"), async ct =>
        {
            var gen = new ProjectGenerator(S.Templates);
            var result = gen.Generate(manifest, ParentDir, association, projectName);
            S.OnUi(() =>
            {
                Steps.Add(new StepReport(Loc.T("Proje dosyaları", "Project files"), StepStatus.Ready, Loc.T($"{result.Files.Count} dosya: {result.ProjectDir}", $"{result.Files.Count} files: {result.ProjectDir}")));
                if (result.RejectedModules.Count > 0)
                    Steps.Add(new StepReport(Loc.T("Uygulanmayan modüller", "Unimplemented modules"), StepStatus.Warning, string.Join(", ", result.RejectedModules) + Loc.T(" → plana gereksinim olarak yazıldı", " → written to plan")));
                var entry = S.Settings.Register(result.ProjectDir);
                S.Settings.Save();
                S.CurrentProject = entry;
            });

            if (engine is null) { S.OnUi(() => Steps.Add(new StepReport(Loc.T("C++ derleme / harita", "C++ build / map"), StepStatus.NotChecked, Loc.T("Motor yok: yapılmadı.", "No engine: skipped.")))); return; }
            if (BuildAfterCreate)
            {
                if (S.System?.CanBuildCpp != true)
                {
                    S.OnUi(() => Steps.Add(new StepReport(Loc.T("C++ derlemesi", "C++ build"), StepStatus.NotChecked, Loc.T("Visual Studio/MSVC veya Windows SDK eksik: derleme yapılmadı.", "Visual Studio/MSVC or Windows SDK missing: not built."))));
                    return;
                }
                var b = await S.Workflow.BuildCppAsync(result.ProjectDir, engine, S.Console.Add, ct);
                S.OnUi(() => Steps.Add(b));
                if (b.Status != StepStatus.Ready) return;
                if (CreateMapAfterBuild && MapLayout is not null)
                {
                    var m = await S.Workflow.CreateMapAsync(result.ProjectDir, engine, MapLayout.Id, manifest.DefaultMapName, true, S.Console.Add, ct);
                    S.OnUi(() => Steps.Add(m));
                }
            }
        });
    }
}
