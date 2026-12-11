using System.Windows;
using System.Windows.Threading;
using Forge.Core.Domain;
using Forge.Core.Import;
using Forge.Core.Storage;
using Forge.Core.Unreal;
using Forge.Desktop.Infrastructure;

namespace Forge.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--smoke-test"))
        {
            SmokeTest.Run(this, e.Args);
            return;
        }
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, a) => WriteCrash(a.ExceptionObject as Exception);

        var settings = AppSettings.Load();
        Loc.Current = settings.Language;
        try
        {
            AppServices.Initialize(settings);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.T("Uygulama başlatılamadı: ", "Startup failed: ") + ex.Message, "Unreal Game Forge", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        // Kurtarma: program aktarım sırasında kapanmışsa yarım kalan işlemleri geri al.
        var recovered = new List<string>();
        foreach (var p in settings.Projects.Where(p => Directory.Exists(p.Dir)))
        {
            try { recovered.AddRange(TransactionalImporter.RecoverInterrupted(p.Dir).Select(id => $"{p.DisplayName}: {id}")); }
            catch (Exception ex) { AppServices.Instance.Console.Add("Recovery error: " + ex.Message); }
        }

        ReloadMainWindow("dashboard");
        if (recovered.Count > 0)
            MessageBox.Show(Loc.T("Program önceki oturumda bir aktarım sırasında kapanmış. Şu yarım işlemler güvenli şekilde geri alındı:\n\n", "The app closed during an import last time. These were rolled back:\n\n") + string.Join("\n", recovered), "Unreal Game Forge");

        // İlk açılış: sistem taraması (arka planda).
        _ = Dispatcher.InvokeAsync(async () =>
        {
            if (MainWindow?.DataContext is ViewModels.MainViewModel m && m.CurrentPage is ViewModels.DashboardViewModel d)
            {
                try { await d.RefreshAsync(); } catch (Exception ex) { AppServices.ShowError(ex); }
                var last = settings.Projects.Where(p => Directory.Exists(p.Dir)).OrderByDescending(p => p.LastOpenedUtc).FirstOrDefault();
                if (last is not null && AppServices.Instance.CurrentProject is null) AppServices.Instance.CurrentProject = last;
            }
        }, DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Dil değişikliğinde ana pencere yeniden oluşturulur; tüm metinler yeni dile göre yüklenir.</summary>
    public void ReloadMainWindow(string page)
    {
        var old = MainWindow;
        var w = new MainWindow();
        MainWindow = w;
        w.Closed += (_, _) => { if (MainWindow == w) Shutdown(); };
        w.Show();
        if (w.DataContext is ViewModels.MainViewModel vm) vm.Navigate(page);
        old?.Close();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteCrash(e.Exception);
        AppServices.ShowError(e.Exception);
        e.Handled = true;
    }

    private static void WriteCrash(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(AppSettings.AppDataDir, "crash");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.txt"), Forge.Core.Diagnostics.Redact.Secrets(ex?.ToString() ?? "unknown"));
        }
        catch (Exception) { }
    }
}
