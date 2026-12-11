using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    private const string Project = "MIT.uproject";
    private const string EditorPath = @"Engine\Binaries\Win64\UnrealEditor.exe";
    private static readonly Assembly Payload = Assembly.GetExecutingAssembly();

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--test")
            {
                Install(args[1]);
                return 0;
            }

            Application.EnableVisualStyles();
            var engine = FindEngine();
            if (engine == null)
            {
                using (var picker = new OpenFileDialog())
                {
                    picker.Title = "Unreal Engine 5.9 için UnrealEditor.exe dosyasını seçin";
                    picker.Filter = "Unreal Editor|UnrealEditor.exe";
                    if (picker.ShowDialog() != DialogResult.OK) return 1;
                    var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(picker.FileName), @"..\..\.."));
                    engine = CompatibleEditor(root);
                    if (engine == null) throw new InvalidOperationException("Uyumlu Unreal Engine 5.9 kurulumu bulunamadı.");
                }
            }

            using (var folders = new FolderBrowserDialog())
            {
                folders.Description = "MIT-GAME klasörünün oluşturulacağı proje dizinini seçin.";
                if (folders.ShowDialog() != DialogResult.OK) return 1;
                var target = Path.Combine(folders.SelectedPath, "MIT-GAME");
                var engineRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(engine), @"..\..\.."));
                if (target.StartsWith(engineRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Motor kurulumunun dışındaki bir proje dizini seçin.");
                var choice = MessageBox.Show("Unreal Engine 5.9\n" + engine + "\n\nProje konumu\n" + target,
                    "MİT Kurulumu", MessageBoxButtons.OKCancel);
                if (choice != DialogResult.OK) return 1;

                Install(target);
                if (MessageBox.Show("MİT projesi kuruldu. Unreal Editor'da açılsın mı?",
                    "MİT Kurulumu", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    Process.Start(engine, "\"" + Path.Combine(target, Project) + "\"");
            }
            return 0;
        }
        catch (Exception error)
        {
            if (args.Length == 0) MessageBox.Show(error.Message, "MİT Kurulumu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            else Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static string CompatibleEditor(string root)
    {
        if (String.IsNullOrWhiteSpace(root)) return null;
        var version = Path.Combine(root, @"Engine\Build\Build.version");
        var editor = Path.Combine(root, EditorPath);
        if (!File.Exists(version) || !File.Exists(editor)) return null;
        var data = File.ReadAllText(version);
        return Regex.IsMatch(data, "\"MajorVersion\"\\s*:\\s*5\\b")
            && Regex.IsMatch(data, "\"MinorVersion\"\\s*:\\s*9\\b") ? editor : null;
    }

    private static string FindEngine()
    {
        var roots = new List<string> {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Epic Games", "UE_5.9"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Epic Games", "UE_5.9")
        };
        using (var registered = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Epic Games\Unreal Engine\Builds"))
        {
            if (registered != null)
                roots.AddRange(registered.GetValueNames().Select(key => registered.GetValue(key) as string));
        }
        using (var installed = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EpicGames\Unreal Engine\5.9"))
        {
            if (installed != null) roots.Add(installed.GetValue("InstalledDirectory") as string);
        }
        return roots.Select(CompatibleEditor).FirstOrDefault(path => path != null);
    }

    private static string Hash(Stream input)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
    }

    private static void Install(string target)
    {
        target = Path.GetFullPath(target);
        if (Directory.Exists(target) || File.Exists(target))
            throw new IOException("Hedef zaten var. Mevcut projeyi korumak için farklı bir konum seçin.");

        var stage = target + ".stage-" + Guid.NewGuid().ToString("N");
        var log = Path.Combine(Path.GetTempPath(), "MIT-install-" + Guid.NewGuid().ToString("N") + ".log");
        Directory.CreateDirectory(stage);
        try
        {
            File.AppendAllText(log, "Hedef: " + target + Environment.NewLine);
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var reader = new StreamReader(Payload.GetManifestResourceStream("manifest")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0) continue;
                    var fields = line.Split(new[] { '\t' }, 2);
                    if (fields.Length != 2 || !Regex.IsMatch(fields[0], "^[a-f0-9]{64}$"))
                        throw new InvalidDataException("Geçersiz manifest.");
                    expected.Add(fields[1], fields[0]);
                }
            }

            using (var archive = new ZipArchive(Payload.GetManifestResourceStream("project"), ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    var name = entry.FullName.Replace('\\', '/');
                    var destination = Path.GetFullPath(Path.Combine(stage, name));
                    if (!destination.StartsWith(stage + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                        || name.Contains(":") || !expected.ContainsKey(name))
                        throw new InvalidDataException("Geçersiz paket yolu: " + name);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (var source = entry.Open())
                    using (var output = new FileStream(destination, FileMode.CreateNew))
                        source.CopyTo(output);
                    using (var input = File.OpenRead(destination))
                    {
                        if (Hash(input) != expected[name]) throw new InvalidDataException("SHA-256 uyuşmuyor: " + name);
                    }
                    expected.Remove(name);
                    File.AppendAllText(log, "Doğrulandı: " + name + Environment.NewLine);
                }
            }
            if (expected.Count != 0 || !File.Exists(Path.Combine(stage, Project))
                || !File.Exists(Path.Combine(stage, @"Content\Maps\IlkIz.umap"))
                || !File.Exists(Path.Combine(stage, @"Docs\Assets.md")))
                throw new InvalidDataException("Proje, harita veya lisans envanteri eksik.");

            File.AppendAllText(log, "Dosya doğrulaması tamamlandı." + Environment.NewLine);
            File.Copy(log, Path.Combine(stage, "MIT-install.log"));
            Directory.Move(stage, target);
        }
        catch (Exception error)
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            File.AppendAllText(log, error + Environment.NewLine);
            throw;
        }
    }
}
