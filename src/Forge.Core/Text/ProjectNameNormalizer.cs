using System.Globalization;
using System.Text;
using Forge.Core.Domain;

namespace Forge.Core.Text;

/// <summary>
/// Görünen oyun adını Unreal'ın geçerli proje/modül tanımlayıcısına çevirir:
/// yalnızca ASCII harf/rakam/alt çizgi, harfle başlar, en fazla 20 karakter, ayrılmış adlar değil.
/// </summary>
public static class ProjectNameNormalizer
{
    public const int MaxLength = 20;

    // Unreal'ın motor modülleri/ön ekleriyle çakışan veya derleme hatasına yol açan adlar.
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "Engine", "Game", "Core", "CoreUObject", "Script", "Object", "Class", "Actor", "World", "Level",
        "Editor", "UnrealEd", "Slate", "SlateCore", "InputCore", "Launch", "Default", "None", "Test", "Temp",
        "Plugins", "Content", "Config", "Source", "Binaries", "Intermediate", "Saved", "Build",
    };

    public static string Normalize(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return "";
        // 1) Türkçe/aksanlı harfleri ASCII'ye çevir, 2) kelimelere böl, 3) PascalCase birleştir.
        //    Tamamı büyük harfli kısa kelimeler (MİT, FBI) kısaltma kabul edilip korunur; uzunlar (TÜRKİYE) Türkiye olur.
        var ascii = new StringBuilder();
        foreach (var ch in displayName.Trim()) ascii.Append(Transliterate(ch));
        var words = new List<string>();
        var cur = new StringBuilder();
        foreach (var ch in ascii.ToString())
        {
            if (char.IsAsciiLetterOrDigit(ch)) cur.Append(ch);
            else
            {
                if (cur.Length > 0) { words.Add(cur.ToString()); cur.Clear(); }
                if (ch == '_' && words.Count > 0) words.Add("_");
            }
        }
        if (cur.Length > 0) words.Add(cur.ToString());
        var sb = new StringBuilder();
        foreach (var w in words)
        {
            if (w == "_") { sb.Append('_'); continue; }
            bool allUpper = w.All(c => !char.IsAsciiLetterLower(c));
            var word = allUpper && w.Count(char.IsAsciiLetter) > 3 ? w[0] + w[1..].ToLowerInvariant() : w;
            sb.Append(char.ToUpperInvariant(word[0])).Append(word[1..]);
        }
        var s = sb.ToString().Trim('_');
        if (s.Length == 0) return "";
        if (char.IsAsciiDigit(s[0])) s = "G" + s;
        if (s.Length > MaxLength) s = s[..MaxLength].TrimEnd('_');
        if (Reserved.Contains(s)) s = (s + "Game").Length <= MaxLength ? s + "Game" : s[..Math.Min(s.Length, MaxLength - 1)] + "G";
        return s;
    }

    private static string Transliterate(char c) => c switch
    {
        'ı' => "i", 'İ' => "I", 'ş' => "s", 'Ş' => "S", 'ğ' => "g", 'Ğ' => "G",
        'ü' => "u", 'Ü' => "U", 'ö' => "o", 'Ö' => "O", 'ç' => "c", 'Ç' => "C",
        'ß' => "ss", 'æ' => "ae", 'Æ' => "AE", 'ø' => "o", 'Ø' => "O",
        _ => StripDiacritics(c),
    };

    private static string StripDiacritics(char c)
    {
        var d = c.ToString().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in d)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString();
    }

    public static List<string> Validate(string name)
    {
        var e = new List<string>();
        if (string.IsNullOrEmpty(name)) { e.Add(Loc.T("Proje adı boş.", "Project name is empty.")); return e; }
        if (name.Length > MaxLength) e.Add(Loc.T($"Proje adı en fazla {MaxLength} karakter olabilir.", $"Project name may be at most {MaxLength} characters."));
        if (!char.IsAsciiLetter(name[0])) e.Add(Loc.T("Proje adı harfle başlamalı.", "Project name must start with a letter."));
        if (name.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch == '_'))) e.Add(Loc.T("Yalnızca İngilizce harf, rakam ve alt çizgi kullanılabilir.", "Only ASCII letters, digits and underscore are allowed."));
        if (Reserved.Contains(name)) e.Add(Loc.T($"'{name}' Unreal tarafından ayrılmış bir ad.", $"'{name}' is reserved by Unreal."));
        return e;
    }
}
