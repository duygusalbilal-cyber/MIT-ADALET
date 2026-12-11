using System.Text.RegularExpressions;
using Forge.Core.Domain;

namespace Forge.Core.Diagnostics;

public sealed record LogIssue(int LineNumber, string Line, string Severity, string ExplanationTr, string ExplanationEn, string SuggestionTr, string SuggestionEn)
{
    public string Explanation => Loc.T(ExplanationTr, ExplanationEn);
    public string Suggestion => Loc.T(SuggestionTr, SuggestionEn);
}

/// <summary>Unreal/UBT/UAT log satırlarını okunabilir Türkçe açıklamalara çevirir.</summary>
public static partial class LogAnalyzer
{
    private sealed record Pattern(Regex Rx, string Sev, string ExTr, string ExEn, string SugTr, string SugEn);

    private static readonly List<Pattern> Patterns = new()
    {
        new(new("Visual Studio.*(not found|could not be found|Unable to find)|Unable to find valid .*MSVC|No valid Visual C\\+\\+ toolchain|Unable to find valid .*toolchain", RegexOptions.IgnoreCase), "Hata",
            "Visual Studio / MSVC araç zinciri bulunamadı.", "Visual Studio / MSVC toolchain was not found.",
            "Visual Studio Installer'da 'C++ ile oyun geliştirme' iş yükünü ve önerilen MSVC sürümünü kurun.", "Install the 'Game development with C++' workload and the recommended MSVC."),
        new(new("Windows SDK.*not (found|installed)|Unable to find.*Windows SDK", RegexOptions.IgnoreCase), "Hata",
            "Windows SDK eksik.", "Windows SDK is missing.", "Visual Studio Installer'dan Windows 10/11 SDK ekleyin.", "Add a Windows 10/11 SDK in Visual Studio Installer."),
        new(new(@"error C\d{4}:"), "Hata", "C++ derleme hatası.", "C++ compile error.",
            "Belirtilen dosya ve satırı açın; hata kodunu (Cxxxx) arayın.", "Open the file/line shown; look up the Cxxxx code."),
        new(new(@"error LNK\d{4}:"), "Hata", "Bağlama (linker) hatası: eksik modül bağımlılığı olabilir.", "Linker error: possibly a missing module dependency.",
            "Build.cs içindeki PublicDependencyModuleNames listesini kontrol edin.", "Check PublicDependencyModuleNames in Build.cs."),
        new(new("UnrealHeaderTool failed|UHT.*error|: Error: .*UCLASS|Unable to find '(class|struct)'", RegexOptions.IgnoreCase), "Hata",
            "Unreal Header Tool (UHT) hatası: UCLASS/UPROPERTY tanımı geçersiz.", "Unreal Header Tool error: invalid UCLASS/UPROPERTY declaration.",
            "İlgili başlık dosyasındaki makroları ve .generated.h include sırasını kontrol edin.", "Check the macros and the .generated.h include order."),
        new(new("modules are missing or built with a different engine version", RegexOptions.IgnoreCase), "Hata",
            "Proje modülleri bu motor sürümüyle derlenmemiş.", "Project modules are not built for this engine version.",
            "Derleme Merkezi'nden 'C++ Editor derlemesi' çalıştırın.", "Run 'C++ editor build' from the Build Center."),
        new(new("LogCook: Error|Cook failed|Error_UnknownCookFailure", RegexOptions.IgnoreCase), "Hata",
            "Cook (içerik hazırlama) aşaması başarısız.", "Cook stage failed.",
            "Logdaki ilk 'LogCook: Error' satırındaki varlığı açıp kaydedin veya referansı düzeltin.", "Open/fix the asset named in the first 'LogCook: Error' line."),
        new(new("Failed to load .*(asset|package)|Missing (cooked )?package|Couldn't find file for package", RegexOptions.IgnoreCase), "Hata",
            "Eksik veya bozuk varlık referansı.", "Missing or broken asset reference.",
            "Sağlık Merkezi'nde 'Editor referans doğrulaması'nı çalıştırın.", "Run 'Editor reference validation' in the Health Center."),
        new(new("Blueprint.*(failed to compile|Compile error)|LogBlueprint: Error", RegexOptions.IgnoreCase), "Hata",
            "Blueprint derleme hatası.", "Blueprint compile error.", "Blueprint'i Editor'da açıp derleyin.", "Open and compile the Blueprint in the editor."),
        new(new("not enough space|There is not enough space on the disk|ERROR_DISK_FULL", RegexOptions.IgnoreCase), "Hata",
            "Disk alanı yetersiz.", "Not enough disk space.", "Çıktı diskinde en az 50 GB boş alan açın.", "Free at least 50 GB on the output disk."),
        new(new("Access (to the path .* )?is denied|UnauthorizedAccess", RegexOptions.IgnoreCase), "Hata",
            "Dosya erişim izni reddedildi.", "File access denied.",
            "Dosya başka bir programda açık olabilir (Editor, antivirüs). Kapatıp yeniden deneyin.", "A file may be locked (editor, antivirus). Close it and retry."),
        new(new("Plugin '([^']+)' (failed to load|could not be found)", RegexOptions.IgnoreCase), "Hata",
            "Gerekli plugin bulunamadı veya yüklenemedi.", "A required plugin was not found or failed to load.",
            "Plugin'i proje Plugins klasörüne ekleyin veya .uproject'ten kaldırın.", "Add the plugin to the project Plugins folder or remove it from .uproject."),
        new(new(@"\bwarning\b", RegexOptions.IgnoreCase), "Uyarı", "Uyarı.", "Warning.", "", ""),
    };

    public static List<LogIssue> Analyze(IEnumerable<string> lines, int max = 500)
    {
        var res = new List<LogIssue>();
        int n = 0;
        foreach (var line in lines)
        {
            n++;
            foreach (var p in Patterns)
            {
                if (!p.Rx.IsMatch(line)) continue;
                res.Add(new LogIssue(n, line.Length > 400 ? line[..400] + "…" : line, p.Sev, p.ExTr, p.ExEn, p.SugTr, p.SugEn));
                break;
            }
            if (res.Count >= max) break;
        }
        return res;
    }

    public static bool LooksLikeError(string line) =>
        line.Contains("error", StringComparison.OrdinalIgnoreCase) && !line.Contains("0 error", StringComparison.OrdinalIgnoreCase)
        || line.Contains("BUILD FAILED", StringComparison.Ordinal);
}
