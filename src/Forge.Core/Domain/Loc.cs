namespace Forge.Core.Domain;

/// <summary>Arayüz dili. Çekirdek mesajlar iki dilde tutulur; varsayılan Türkçe.</summary>
public enum UiLanguage { Turkish, English }

public static class Loc
{
    public static UiLanguage Current { get; set; } = UiLanguage.Turkish;

    /// <summary>Etkin dile göre Türkçe veya İngilizce metni döndürür.</summary>
    public static string T(string tr, string en) => Current == UiLanguage.English ? en : tr;
}
