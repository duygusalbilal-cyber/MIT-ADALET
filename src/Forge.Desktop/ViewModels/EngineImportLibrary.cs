using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Forge.Core.Backup;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Projects;
using Forge.Core.Unreal;
using Forge.Desktop.Infrastructure;
using Microsoft.Win32;

namespace Forge.Desktop.ViewModels;

public sealed class EngineRow
{
    public required EngineInstallation Engine { get; init; }
    public string Version => Engine.Version.ToString();
    public string Root => Engine.RootDir;
    public string Source => Engine.Source.ToString();
    public string Association => Engine.Association;
    public string Editor => Engine.HasEditor ? "✓" : "✗";
    public string Uat => Engine.HasUat ? "✓" : "✗";
    public string Compatibility => EngineDiscovery.Compatibility(Engine.Version).Message;
}

public sealed class EnginesViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<EngineRow> Rows { get; } = new();
    private EngineRow? _selected;
    public EngineRow? Selected { get => _selected; set => Set(ref _selected, value); }
    public ICommand UseCommand { get; }
    public ICommand AddManualCommand { get; }
    public ICommand RescanCommand { get; }
    public ICommand OpenLauncherCommand { get; }

    public EnginesViewModel()
    {
        UseCommand = new RelayCommand(_ => { if (Selected is not null) { S.SelectedEngine = Selected.Engine; Raise(nameof(S)); S.Status = Loc.T("Seçili motor: UE ", "Selected engine: UE ") + Selected.Version; } }, _ => Selected is not null);
        AddManualCommand = new AsyncCommand(async _ =>
        {
            var d = new OpenFolderDialog { Title = Loc.T("Unreal Engine kök klasörü (içinde Engine/ olan)", "Unreal Engine root folder (contains Engine/)") };
            if (d.ShowDialog() != true) return;
            if (EngineDiscovery.ReadBuildVersion(d.FolderName) is null) { MessageBox.Show(Loc.T("Bu klasörde Engine/Build/Build.version yok: geçerli bir Unreal Engine kurulumu değil.", "No Engine/Build/Build.version here: not a valid Unreal Engine install.")); return; }
            S.Settings.ManualEngineRoots.Add(d.FolderName);
            S.Settings.Save();
            await RescanAsync();
        });
        RescanCommand = new AsyncCommand(_ => RescanAsync());
        OpenLauncherCommand = new RelayCommand(_ =>
        {
            try { Process.Start(new ProcessStartInfo("com.epicgames.launcher://ue") { UseShellExecute = true }); }
            catch (Exception) { MessageBox.Show(Loc.T("Epic Games Launcher bulunamadı. Unreal Engine kurulumu için Launcher'ı kendiniz yükleyin; Forge motor kurmaz.", "Epic Games Launcher not found. Forge does not install engines.")); }
        });
        OnShown();
    }

    public void OnShown()
    {
        Rows.Clear();
        foreach (var e in S.Engines) Rows.Add(new EngineRow { Engine = e });
    }

    private async Task RescanAsync()
    {
        await S.RunAsync(Loc.T("Motorlar taranıyor", "Scanning engines"), _ =>
        {
            var r = SystemProbe.Run(S.Settings.DefaultProjectsDir, S.Settings.ManualEngineRoots);
            S.OnUi(() => { S.System = r; if (S.SelectedEngine is null) S.SelectedEngine = r.Engines.FirstOrDefault(e => e.IsSupported); OnShown(); });
            return Task.CompletedTask;
        });
    }
}

public sealed class ImportViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public ObservableCollection<string> Sources { get; } = new();
    public ObservableCollection<ImportItem> Items { get; } = new();
    public ObservableCollection<string> Warnings { get; } = new();
    public ObservableCollection<TxJournal> History { get; } = new();
    private ImportPlan? _plan;
    private string _summary = "";
    public string Summary { get => _summary; set => Set(ref _summary, value); }
    private bool _overwrite;
    public bool Overwrite { get => _overwrite; set => Set(ref _overwrite, value); }
    public string SkeletonForAnimations { get; set; } = "";
    public string DialogueRowStruct => S.CurrentProject is { } p ? $"/Script/{p.Name}.ForgeDialogueLine" : "";

    public ICommand AddFilesCommand { get; }
    public ICommand AddFolderCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand AnalyzeCommand { get; }
    public ICommand ImportCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand RecheckCommand { get; }
    public ICommand DropCommand { get; }

    public ImportViewModel()
    {
        DropCommand = new RelayCommand(p => { if (p is string[] f) AddPaths(f); });
        AddFilesCommand = new RelayCommand(_ =>
        {
            var d = new OpenFileDialog { Multiselect = true, Filter = Loc.T("Desteklenen dosyalar", "Supported files") + "|*.zip;*.uasset;*.umap;*.fbx;*.gltf;*.glb;*.obj;*.png;*.jpg;*.jpeg;*.exr;*.tga;*.wav;*.ogg;*.flac;*.cpp;*.h;*.hpp;*.csv;*.json;*.uplugin;*.ini|" + Loc.T("Tüm dosyalar", "All files") + "|*.*" };
            if (d.ShowDialog() == true) AddPaths(d.FileNames);
        });
        AddFolderCommand = new RelayCommand(_ =>
        {
            var d = new OpenFolderDialog { Multiselect = true };
            if (d.ShowDialog() == true) AddPaths(d.FolderNames);
        });
        ClearCommand = new RelayCommand(_ => { Sources.Clear(); Items.Clear(); Warnings.Clear(); _plan = null; Summary = ""; });
        AnalyzeCommand = new AsyncCommand(_ => AnalyzeAsync(), _ => Sources.Count > 0 && !S.IsBusy);
        RecheckCommand = new RelayCommand(_ => { if (_plan is not null) { TransactionalImporter.RecomputeConflicts(_plan); Refresh(); } });
        ImportCommand = new AsyncCommand(_ => ImportAsync(), _ => _plan is not null && !S.IsBusy);
        UndoCommand = new AsyncCommand(async p =>
        {
            if (p is not TxJournal j) return;
            if (MessageBox.Show(Loc.T("Bu aktarım geri alınsın mı? Eklenen dosyalar silinir, üzerine yazılanlar geri yüklenir.", "Undo this import?"), "Unreal Game Forge", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await S.RunAsync(Loc.T("Aktarım geri alınıyor", "Undoing import"), _ => { TransactionalImporter.Undo(j.ProjectDir, j.Id); return Task.CompletedTask; });
            LoadHistory();
        });
        OnShown();
    }

    public void OnShown() => LoadHistory();

    private void LoadHistory()
    {
        History.Clear();
        if (!S.HasProject) return;
        foreach (var j in TransactionalImporter.History(S.CurrentProject!.Dir).Take(30)) History.Add(j);
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        foreach (var p in paths) if (!Sources.Contains(p)) Sources.Add(p);
    }

    private async Task AnalyzeAsync()
    {
        var project = S.RequireProject();
        await S.RunAsync(Loc.T("Kaynaklar inceleniyor", "Inspecting sources"), async ct =>
        {
            var plan = await new TransactionalImporter().PlanAsync(project.Dir, Sources.ToList(), null, ct);
            foreach (var i in plan.Items)
            {
                if (i.Kind == AssetKind.Animation && SkeletonForAnimations.Length > 0) i.Skeleton = SkeletonForAnimations;
                if (i.Kind == AssetKind.DataTableCsv) i.RowStruct = DialogueRowStruct;
            }
            S.OnUi(() => { _plan = plan; Refresh(); });
        });
    }

    private void Refresh()
    {
        Items.Clear(); Warnings.Clear();
        if (_plan is null) return;
        foreach (var i in _plan.Items) Items.Add(i);
        foreach (var w in _plan.Warnings) Warnings.Add(w);
        var sel = _plan.Items.Where(i => i.Selected && i.Method != ImportMethod.Unsupported).ToList();
        Summary = Loc.T(
            $"{_plan.Items.Count} dosya bulundu · {sel.Count} aktarılacak ({BytesToText.Format(_plan.TotalBytes)}) · {sel.Count(i => i.Method == ImportMethod.EditorImport)} tanesi Unreal Editor ile içe aktarılacak · {sel.Count(i => i.Conflict)} çakışma · {_plan.Items.Count(i => i.Method == ImportMethod.Unsupported)} desteklenmiyor",
            $"{_plan.Items.Count} files · {sel.Count} to import ({BytesToText.Format(_plan.TotalBytes)}) · {sel.Count(i => i.Method == ImportMethod.EditorImport)} via Unreal Editor · {sel.Count(i => i.Conflict)} conflicts · {_plan.Items.Count(i => i.Method == ImportMethod.Unsupported)} unsupported");
    }

    private async Task ImportAsync()
    {
        var plan = _plan!;
        var project = S.RequireProject();
        TransactionalImporter.RecomputeConflicts(plan);
        if (plan.Items.Any(i => i.Selected && i.Conflict) && !Overwrite)
        {
            MessageBox.Show(Loc.T("Çakışan hedefler var. Hedef klasörü düzeltin veya 'Çakışanların üzerine yaz (yedeklenir)' seçeneğini işaretleyin.", "There are conflicts. Fix targets or enable overwrite (backed up)."));
            return;
        }
        var needsEditor = plan.Items.Any(i => i.Selected && i.Method == ImportMethod.EditorImport);
        EngineInstallation? engine = needsEditor ? S.RequireEngineFor(project.Dir) : null;

        await S.RunAsync(Loc.T("Dosyalar aktarılıyor", "Importing files"), async ct =>
        {
            if (S.Settings.AutoBackupBeforeImport)
            {
                S.OnUi(() => S.Status = Loc.T("Aktarım öncesi proje yedeği alınıyor…", "Backing up project before import…"));
                var b = await BackupService.CreateAsync(project.Dir, S.Settings.BackupDir, Loc.T("Aktarım öncesi otomatik yedek", "Automatic backup before import"), null, ct);
                S.OnUi(() => { project.LastBackupUtc = DateTime.UtcNow; S.Settings.Save(); });
                S.Console.Add("Yedek: " + b.ZipPath);
            }
            var progress = new Progress<ImportProgress>(p =>
            {
                S.Indeterminate = p.BytesTotal == 0;
                S.Progress = p.BytesTotal == 0 ? 0 : 100.0 * p.BytesDone / p.BytesTotal;
                S.Status = $"{p.Phase}: {p.Current}";
            });
            var op = S.Log.Start(Loc.T("Dosya aktarımı", "File import"), project.Name, project.Dir);
            var j = await new TransactionalImporter().ExecuteAsync(plan, Overwrite, engine is null ? null : S.Workflow.EditorImporter(engine, l => { S.Console.Add(l); S.Log.Line(op, l); }), progress, ct);
            op.Files.AddRange(j.Items.Where(i => i.Status is ItemStatus.Copied or ItemStatus.Imported).Select(i => i.TargetRelativeFile));
            S.Log.Finish(op, j.State == TxState.Committed ? Forge.Core.Diagnostics.OperationResult.Success : Forge.Core.Diagnostics.OperationResult.Failed, j.Error);
            S.OnUi(() =>
            {
                Refresh();
                LoadHistory();
                if (j.State == TxState.Committed)
                    MessageBox.Show(Loc.T($"Aktarım tamamlandı ve doğrulandı: {j.Items.Count(i => i.Status is ItemStatus.Copied or ItemStatus.Imported)} öğe.", $"Import committed and verified: {j.Items.Count(i => i.Status is ItemStatus.Copied or ItemStatus.Imported)} items."), "Unreal Game Forge");
                else
                    MessageBox.Show(Loc.T("Aktarım BAŞARISIZ oldu ve geri alındı.\n\n", "Import FAILED and was rolled back.\n\n") + j.Error, "Unreal Game Forge", MessageBoxButton.OK, MessageBoxImage.Warning);
            });
        });
    }
}

public sealed class AssetRow
{
    public required string Path { get; init; }
    public required string Relative { get; init; }
    public required string Type { get; init; }
    public long Size { get; init; }
    public DateTime Modified { get; init; }
}

/// <summary>Projedeki .uasset/.umap dosyalarını listeler (salt okunur). Karakter görünümü Characters klasörüne süzer.</summary>
public sealed class LibraryViewModel : ObservableObject, IPage
{
    public AppServices S => AppServices.Instance;
    public bool CharactersOnly { get; }
    public ObservableCollection<AssetRow> Assets { get; } = new();
    private string _filter = "";
    public string Filter { get => _filter; set { if (Set(ref _filter, value)) Load(); } }
    private string _info = "";
    public string Info { get => _info; set => Set(ref _info, value); }
    public string Title => CharactersOnly ? Loc.T("Karakterler", "Characters") : Loc.T("Varlık Kütüphanesi", "Asset Library");
    public string Note => CharactersOnly
        ? Loc.T("Karakterler Dosya Aktarma ile eklenir (FBX içinde iskelet varsa Skeletal Mesh olarak). Animasyonlar için iskelet yolunu aktarım sayfasında girin. Retarget ve Animation Blueprint üretimi bu sürümde YOK; Unreal Editor'da yapılmalı. İnsan modeli veya animasyon üretilmez.",
                "Characters are added via File Import. Retargeting and Animation Blueprint generation are NOT in this version.")
        : Loc.T("Proje Content klasöründeki Unreal varlıkları. Referans denetimi için Test Merkezi'ndeki Editor doğrulamasını kullanın.", "Unreal assets in Content. Use Editor validation in the Test Center for references.");
    public ICommand RefreshCommand { get; }
    public ICommand RevealCommand { get; }

    public LibraryViewModel(bool charactersOnly)
    {
        CharactersOnly = charactersOnly;
        RefreshCommand = new RelayCommand(_ => Load());
        RevealCommand = new RelayCommand(p => { if (p is AssetRow r) Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{r.Path}\"") { UseShellExecute = true }); });
        Load();
    }

    public void OnShown() => Load();

    private void Load()
    {
        Assets.Clear();
        if (!S.HasProject) { Info = Loc.T("Proje seçilmedi.", "No project selected."); return; }
        var content = Path.Combine(S.CurrentProject!.Dir, "Content");
        if (!Directory.Exists(content)) { Info = Loc.T("Content klasörü yok.", "No Content folder."); return; }
        var root = CharactersOnly ? Path.Combine(content, "Characters") : content;
        if (!Directory.Exists(root)) { Info = Loc.T("Henüz karakter aktarılmamış (Content/Characters yok).", "No characters imported yet."); return; }
        foreach (var f in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".umap", StringComparison.OrdinalIgnoreCase)))
        {
            var rel = Path.GetRelativePath(content, f).Replace('\\', '/');
            if (Filter.Length > 0 && !rel.Contains(Filter, StringComparison.OrdinalIgnoreCase)) continue;
            var name = Path.GetFileNameWithoutExtension(f);
            var fi = new FileInfo(f);
            Assets.Add(new AssetRow
            {
                Path = f, Relative = "/Game/" + rel[..rel.LastIndexOf('.')], Size = fi.Length, Modified = fi.LastWriteTime,
                Type = f.EndsWith(".umap", StringComparison.OrdinalIgnoreCase) ? "Map" : name.Split('_')[0] switch
                {
                    "SK" => "Skeletal Mesh", "SM" => "Static Mesh", "T" => "Texture", "M" or "MI" => "Material", "A" or "AS" => "Animation",
                    "S" => "Sound", "DT" => "DataTable", "BP" => "Blueprint", "ABP" => "Anim Blueprint", "PHYS" or "PA" => "Physics Asset",
                    _ when name.EndsWith("_Skeleton") => "Skeleton", _ when name.EndsWith("_PhysicsAsset") => "Physics Asset",
                    _ => Loc.T("Unreal varlığı (tür adlandırmadan anlaşılamadı)", "Unreal asset (type unknown from name)"),
                },
            });
        }
        Info = Loc.T($"{Assets.Count} varlık. Tür, adlandırma kuralından tahmin edilir (SK_, SM_, T_…).", $"{Assets.Count} assets. Type is guessed from naming (SK_, SM_, T_…).");
    }
}
