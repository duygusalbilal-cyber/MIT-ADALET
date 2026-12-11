using System.Text;
using Forge.Core.Domain;

namespace Forge.Core.Import;

public enum AssetKind
{
    Unknown, UnrealAsset, UnrealMap, StaticMesh, SkeletalMesh, Animation, Texture, Audio, CppSource, CppHeader,
    DataTableCsv, Json, Plugin, ProjectFile, Config, Archive,
}

/// <summary>Bir kaynağın Unreal'a nasıl alınacağı.</summary>
public enum ImportMethod
{
    /// <summary>Dosya olduğu gibi proje klasörüne kopyalanır (.uasset/.umap/C++/plugin/config).</summary>
    Copy,
    /// <summary>Unreal Editor içinde AssetImportTask ile .uasset'e dönüştürülür (FBX, PNG, WAV...).</summary>
    EditorImport,
    /// <summary>Desteklenmiyor: aktarılmaz.</summary>
    Unsupported,
}

public sealed record Classification(AssetKind Kind, ImportMethod Method, string TargetFolder, string ReasonTr, string ReasonEn, int Confidence)
{
    public string Reason => Loc.T(ReasonTr, ReasonEn);
}

/// <summary>
/// Dosyanın türünü yalnızca uzantıya göre değil; içerik imzası (FBX düğümleri, .uasset sihirli sayısı)
/// ve kaynak klasör yapısına göre belirler. Önerilen hedef kullanıcı tarafından değiştirilebilir.
/// </summary>
public static class AssetClassifier
{
    public const uint UAssetMagic = 0x9E2A83C1; // PACKAGE_FILE_TAG

    public static Classification Classify(string path, string? sourceRoot = null)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var name = Path.GetFileNameWithoutExtension(path);
        var hints = (sourceRoot is not null ? Path.GetRelativePath(sourceRoot, path) : path).Replace('\\', '/').ToLowerInvariant();

        switch (ext)
        {
            case ".uasset":
            case ".umap":
                if (!HasUAssetMagic(path))
                    return new(AssetKind.Unknown, ImportMethod.Unsupported, "", "Unreal paket imzası yok: dosya bozuk veya sahte.", "Missing Unreal package signature: corrupt or fake file.", 100);
                var contentRel = ContentRelative(path);
                var kind = ext == ".umap" ? AssetKind.UnrealMap : AssetKind.UnrealAsset;
                var sub = ext == ".umap" ? "Map" : SubtypeFromName(name);
                if (contentRel is not null)
                    return new(kind, ImportMethod.Copy, "Content/" + Path.GetDirectoryName(contentRel)!.Replace('\\', '/'),
                        $"[{sub}] Kaynaktaki Content/ yapısı korunuyor: Unreal referansları paket yoluna bağlıdır.", $"[{sub}] Keeping source Content/ layout: Unreal references depend on package paths.", 95);
                return new(kind, ImportMethod.Copy, ext == ".umap" ? "Content/Maps" : "Content/Imported",
                    $"[{sub}] UYARI: Kaynakta Content/ klasörü yok. Taşınan .uasset'in referansları kırılabilir; mümkünse Editor'dan 'Migrate' ile aktarın.",
                    $"[{sub}] WARNING: No Content/ folder in source. References may break; prefer Editor 'Migrate'.", 40);
            case ".fbx":
                {
                    var sig = FbxSignature(path);
                    if (sig.HasSkin && !hints.Contains("anim"))
                        return new(AssetKind.SkeletalMesh, ImportMethod.EditorImport, Folder("Characters", name, hints) + "/Meshes",
                            "FBX içinde iskelet/deri (Deformer/Skin) bulundu → Skeletal Mesh.", "Skin deformer found in FBX → Skeletal Mesh.", 85);
                    if (sig.HasAnimation && (!sig.HasGeometry || hints.Contains("anim")))
                        return new(AssetKind.Animation, ImportMethod.EditorImport, Folder("Characters", name, hints) + "/Animations",
                            "FBX animasyon yığını içeriyor, geometri yok → Animasyon (iskelet seçilmeli).", "FBX has animation stacks and no geometry → Animation (choose skeleton).", 75);
                    return new(AssetKind.StaticMesh, ImportMethod.EditorImport, "Content/Meshes",
                        "FBX'te iskelet bulunmadı → Static Mesh.", "No skeleton found in FBX → Static Mesh.", 70);
                }
            case ".gltf":
            case ".glb":
                return new(AssetKind.StaticMesh, ImportMethod.EditorImport, "Content/Meshes", "glTF: Interchange içe aktarıcısıyla alınır (UE 5.1+).", "glTF: imported via Interchange (UE 5.1+).", 60);
            case ".obj":
                return new(AssetKind.StaticMesh, ImportMethod.EditorImport, "Content/Meshes", "OBJ → Static Mesh.", "OBJ → Static Mesh.", 80);
            case ".png": case ".jpg": case ".jpeg": case ".exr": case ".tga": case ".hdr": case ".bmp":
                return new(AssetKind.Texture, ImportMethod.EditorImport, hints.Contains("character") ? Folder("Characters", name, hints) + "/Textures" : "Content/Textures",
                    "Görsel → Texture.", "Image → Texture.", 90);
            case ".wav": case ".ogg": case ".flac":
                return new(AssetKind.Audio, ImportMethod.EditorImport, hints.Contains("voice") || hints.Contains("ses") || hints.Contains("dialog") ? "Content/Audio/Voice" : "Content/Audio",
                    "Ses → Sound Wave.", "Audio → Sound Wave.", 90);
            case ".mp3":
                return new(AssetKind.Audio, ImportMethod.Unsupported, "", "MP3 Unreal tarafından doğrudan içe aktarılmaz; WAV'a dönüştürün.", "MP3 is not imported by Unreal; convert to WAV.", 100);
            case ".cpp":
                return new(AssetKind.CppSource, ImportMethod.Copy, "Source/{{PROJECT}}/" + SourceSub(hints, "Private"), "C++ kaynak → proje modülü.", "C++ source → project module.", 80);
            case ".h": case ".hpp": case ".inl":
                return new(AssetKind.CppHeader, ImportMethod.Copy, "Source/{{PROJECT}}/" + SourceSub(hints, "Public"), "C++ başlık → proje modülü.", "C++ header → project module.", 80);
            case ".cs" when name.EndsWith(".Build") || name.EndsWith(".Target"):
                return new(AssetKind.CppSource, ImportMethod.Copy, "Source/{{PROJECT}}", "Build/Target kuralı.", "Build/Target rules.", 60);
            case ".csv":
                return new(AssetKind.DataTableCsv, ImportMethod.EditorImport, "Content/Data", "CSV → DataTable (satır yapısı seçilmeli).", "CSV → DataTable (row struct required).", 70);
            case ".json":
                return new(AssetKind.Json, ImportMethod.Copy, "Content/Data/Raw", "JSON ham veri olarak kopyalanır (pakete dahil edilmez).", "JSON copied as raw data (not packaged).", 60);
            case ".uplugin":
                return new(AssetKind.Plugin, ImportMethod.Copy, "Plugins/" + name, "Plugin tanımı → proje Plugins klasörü (motor klasörüne değil).", "Plugin descriptor → project Plugins folder (not engine).", 90);
            case ".ini":
                return new(AssetKind.Config, ImportMethod.Copy, "Config", "Yapılandırma dosyası: mevcut ini'nin üzerine yazmadan önce yedeklenir.", "Config file: backed up before overwrite.", 50);
            case ".uproject":
                return new(AssetKind.ProjectFile, ImportMethod.Unsupported, "", "Başka bir .uproject aktarılamaz; projeyi 'Projelerim'den açın.", "Another .uproject cannot be imported; open it from 'My Projects'.", 100);
            case ".zip":
                return new(AssetKind.Archive, ImportMethod.Copy, "", "ZIP güvenli biçimde açılır ve içeriği ayrı ayrı sınıflandırılır.", "ZIP is safely extracted and each entry classified.", 100);
            case ".exe": case ".dll": case ".bat": case ".cmd": case ".ps1": case ".vbs": case ".js": case ".msi":
                return new(AssetKind.Unknown, ImportMethod.Unsupported, "", "Çalıştırılabilir dosyalar aktarılmaz.", "Executables are not imported.", 100);
            default:
                return new(AssetKind.Unknown, ImportMethod.Unsupported, "", $"Desteklenmeyen biçim: {ext}", $"Unsupported format: {ext}", 100);
        }
    }

    /// <summary>
    /// .uasset alt türü Unreal adlandırma kuralından tahmin edilir (gerçek tür yalnızca Editor'da kesinleşir):
    /// Character, Mesh, Material, Texture, Animation, Audio, Blueprint, Data Asset, UI, Cinematic.
    /// </summary>
    public static string SubtypeFromName(string name)
    {
        var p = name.Split('_')[0].ToUpperInvariant();
        return p switch
        {
            "SK" or "SKM" or "SKEL" or "PHYS" or "PA" => "Character",
            "SM" => "Mesh",
            "M" or "MI" or "MF" or "MAT" => "Material",
            "T" or "TX" or "TEX" => "Texture",
            "A" or "AS" or "AM" or "ABP" or "BS" or "ANIM" => "Animation",
            "S" or "SW" or "SC" or "SFX" or "MS" => "Audio",
            "BP" or "B" => "Blueprint",
            "DA" or "DT" or "DATA" => "Data Asset",
            "WBP" or "UI" or "W" => "UI",
            "LS" or "SEQ" or "CINE" => "Cinematic",
            _ => "Unreal asset",
        };
    }

    private static string Folder(string root, string name, string hints)
    {
        // "Characters/Hero/..." gibi kaynak klasör adlarını koru.
        var parts = hints.Split('/');
        int i = Array.FindIndex(parts, p => p is "characters" or "karakterler" or "character");
        if (i >= 0 && i + 1 < parts.Length - 1) return $"Content/Characters/{Sanitize(parts[i + 1])}";
        return $"Content/{root}/{Sanitize(name.Split('_', '-').FirstOrDefault(p => p.Length > 2 && !p.Equals("SK", StringComparison.OrdinalIgnoreCase)) ?? name)}";
    }

    private static string SourceSub(string hints, string def)
    {
        if (hints.Contains("/public/")) return "Public";
        if (hints.Contains("/private/")) return "Private";
        return def;
    }

    public static string Sanitize(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s) sb.Append(char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '_');
        var r = sb.ToString().Trim('_');
        return r.Length == 0 ? "Asset" : char.ToUpperInvariant(r[0]) + r[1..];
    }

    /// <summary>Yolda "Content" klasörü varsa onun altındaki göreli yolu döndürür.</summary>
    public static string? ContentRelative(string path)
    {
        var parts = Path.GetFullPath(path).Replace('\\', '/').Split('/');
        int i = Array.FindLastIndex(parts, p => p.Equals("Content", StringComparison.OrdinalIgnoreCase));
        if (i < 0 || i == parts.Length - 1) return null;
        return string.Join('/', parts[(i + 1)..]);
    }

    public static bool HasUAssetMagic(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            Span<byte> b = stackalloc byte[4];
            if (fs.Read(b) != 4) return false;
            return BitConverter.ToUInt32(b) == UAssetMagic;
        }
        catch (IOException) { return false; }
    }

    public sealed record FbxInfo(bool IsFbx, bool HasSkin, bool HasAnimation, bool HasGeometry);

    /// <summary>
    /// FBX (ikili veya ASCII) içinde düğüm adlarını arar. İkili FBX'te düğüm adları düz ASCII olarak saklanır.
    /// İlk 64 MB taranır; bu sezgiseldir ve kullanıcı düzeltebilir.
    /// </summary>
    public static FbxInfo FbxSignature(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var len = (int)Math.Min(fs.Length, 64L << 20);
            var buf = new byte[len];
            int read = 0;
            while (read < len) { int n = fs.Read(buf, read, len - read); if (n <= 0) break; read += n; }
            var span = buf.AsSpan(0, read);
            bool isBinary = span.StartsWith("Kaydara FBX Binary"u8);
            bool isAscii = !isBinary && (span.IndexOf("FBXHeaderExtension"u8) >= 0);
            if (!isBinary && !isAscii) return new FbxInfo(false, false, false, false);
            bool skin = span.IndexOf("Deformer"u8) >= 0 && (span.IndexOf("Skin"u8) >= 0 || span.IndexOf("Cluster"u8) >= 0);
            bool anim = span.IndexOf("AnimationCurveNode"u8) >= 0 || span.IndexOf("AnimationStack"u8) >= 0 && span.IndexOf("AnimationCurve"u8) >= 0;
            bool geo = span.IndexOf("Vertices"u8) >= 0;
            return new FbxInfo(true, skin, anim, geo);
        }
        catch (IOException) { return new FbxInfo(false, false, false, false); }
    }
}
