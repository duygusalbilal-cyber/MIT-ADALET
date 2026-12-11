using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Forge.Core.Domain;
using Forge.Core.Storage;
using Forge.Desktop.Infrastructure;

namespace Forge.Desktop;

/// <summary>
/// CI duman testi: ayarları geçici klasörde tutar, ana pencereyi iki dilde açar, her sayfaya gider
/// (XAML ve bağlama hatalarını yakalar) ve sonucu dosyaya yazar. Unreal Engine gerektirmez.
/// Kullanım: UnrealGameForge.exe --smoke-test --out=smoke.txt
/// </summary>
internal static class SmokeTest
{
    public static void Run(App app, string[] args)
    {
        var outFile = args.FirstOrDefault(a => a.StartsWith("--out="))?[6..] ?? "smoke-test.txt";
        var log = new List<string>();
        int failures = 0;
        app.DispatcherUnhandledException += (_, e) => { failures++; log.Add("UNHANDLED: " + e.Exception); e.Handled = true; };
        // Veri bağlama hataları (yanlış özellik adı vb.) istisna atmaz; izleyiciyle yakalanır ve başarısızlık sayılır.
        var bindingErrors = new BindingErrorListener();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(bindingErrors);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
        try
        {
            var settings = new AppSettings { FirstRunCompleted = true, DefaultProjectsDir = Path.Combine(Path.GetTempPath(), "forge-smoke-projects") };
            AppServices.Initialize(settings);
            log.Add("templates: " + AppServices.Instance.Templates.Root);
            foreach (var lang in new[] { UiLanguage.Turkish, UiLanguage.English })
            {
                Loc.Current = lang;
                var w = new MainWindow();
                w.Show();
                var vm = (ViewModels.MainViewModel)w.DataContext;
                foreach (var item in vm.Nav)
                {
                    if (!item.IsEnabled) { log.Add($"[{lang}] {item.Key}: disabled ({item.DisabledReason})"); continue; }
                    try
                    {
                        vm.Navigate(item.Key, refresh: true);
                        w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); // şablonların yüklenmesini bekle
                        w.UpdateLayout();
                        log.Add($"[{lang}] {item.Key}: OK ({vm.CurrentPage?.GetType().Name})");
                    }
                    catch (Exception ex) { failures++; log.Add($"[{lang}] {item.Key}: FAIL {ex}"); }
                }
                w.Close();
            }
        }
        catch (Exception ex) { failures++; log.Add("FATAL: " + ex); }
        foreach (var b in bindingErrors.Errors) log.Add("BINDING ERROR: " + b);
        failures += bindingErrors.Errors.Count;
        log.Add(failures == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures})");
        File.WriteAllLines(outFile, log);
        app.Shutdown(failures == 0 ? 0 : 1);
    }
}

internal sealed class BindingErrorListener : TraceListener
{
    public List<string> Errors { get; } = new();
    private string _partial = "";
    public override void Write(string? message) => _partial += message;
    public override void WriteLine(string? message)
    {
        Errors.Add(_partial + message);
        _partial = "";
    }
}
