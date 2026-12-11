using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Forge.Core.Domain;
using Microsoft.Win32;

namespace Forge.Core.Unreal;

public enum CheckState { Ready, Warning, Error, NotChecked }

public sealed record CheckItem(string Name, CheckState State, string Detail);

public sealed class SystemReport
{
    public List<CheckItem> Items { get; } = new();
    public List<EngineInstallation> Engines { get; set; } = new();
    public string? VisualStudioPath { get; set; }
    public string? VisualStudioVersion { get; set; }
    public bool HasMsvc { get; set; }
    public List<string> WindowsSdks { get; set; } = new();
    public string? GitPath { get; set; }
    public string? GhPath { get; set; }
    public string? PythonPath { get; set; }
    public bool CanBuildCpp => HasMsvc && WindowsSdks.Count > 0;
}

/// <summary>Bilgisayarı inceler. Yalnızca okur; hiçbir bileşen kurmaz.</summary>
public static class SystemProbe
{
    public static SystemReport Run(string projectDrive, IEnumerable<string>? manualEngines = null)
    {
        var r = new SystemReport();
        r.Items.Add(new(Loc.T("Windows", "Windows"), OperatingSystem.IsWindowsVersionAtLeast(10) ? CheckState.Ready : CheckState.Error, RuntimeInformation.OSDescription + " " + RuntimeInformation.OSArchitecture));
        r.Items.Add(new(Loc.T("İşlemci", "CPU"), CheckState.Ready, $"{ReadCpuName()} — {Environment.ProcessorCount} {Loc.T("mantıksal çekirdek", "logical cores")}"));

        var ram = TotalRamBytes();
        r.Items.Add(new("RAM", ram switch { 0 => CheckState.NotChecked, < 16L << 30 => CheckState.Warning, _ => CheckState.Ready },
            ram == 0 ? Loc.T("Okunamadı", "Could not read") : $"{ram / (1L << 30)} GB" + (ram < 16L << 30 ? Loc.T(" (UE5 için 32 GB önerilir)", " (32 GB recommended for UE5)") : "")));

        foreach (var (name, vram) in ReadGpus())
            r.Items.Add(new(Loc.T("Ekran kartı", "GPU"), vram is > 0 and < 6L << 30 ? CheckState.Warning : CheckState.Ready,
                name + (vram > 0 ? $" — {vram / (1L << 20)} MB VRAM" : Loc.T(" — VRAM okunamadı", " — VRAM unknown"))));

        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(projectDrive)) ?? projectDrive);
            var free = drive.AvailableFreeSpace;
            r.Items.Add(new(Loc.T("Proje diski boş alan", "Project disk free space"), free < 50L << 30 ? (free < 20L << 30 ? CheckState.Error : CheckState.Warning) : CheckState.Ready,
                $"{drive.Name} {free / (1L << 30)} GB" + (free < 50L << 30 ? Loc.T(" (paketleme için 50 GB+ önerilir)", " (50 GB+ recommended)") : "")));
        }
        catch (Exception ex) { r.Items.Add(new(Loc.T("Proje diski", "Project disk"), CheckState.NotChecked, ex.Message)); }

        r.Engines = EngineDiscovery.DiscoverAll(manualEngines);
        if (r.Engines.Count == 0)
            r.Items.Add(new("Unreal Engine", CheckState.Error, Loc.T("Kurulu Unreal Engine 5 bulunamadı. Epic Games Launcher'dan kurun veya Ayarlar'dan motor klasörünü ekleyin.", "No Unreal Engine 5 found. Install via Epic Games Launcher or add the folder in Settings.")));
        foreach (var e in r.Engines)
        {
            var (lvl, msg) = EngineDiscovery.Compatibility(e.Version);
            var state = !e.HasEditor ? CheckState.Error : lvl == SupportLevel.NotImplemented ? CheckState.Error : CheckState.Ready;
            r.Items.Add(new($"Unreal Engine {e.Version}", state,
                $"{e.RootDir}\n{Loc.T("Editor", "Editor")}: {(e.HasEditor ? "✓" : "✗")}  UAT: {(e.HasUat ? "✓" : "✗")}  Build.bat: {(e.HasBuildBat ? "✓" : "✗")}\n{msg}"));
        }

        ProbeVisualStudio(r);
        r.Items.Add(new("Visual Studio", r.VisualStudioPath is null ? CheckState.Error : CheckState.Ready,
            r.VisualStudioPath is null ? Loc.T("Bulunamadı (C++ projeleri derlenemez).", "Not found (C++ projects cannot be built).") : $"{r.VisualStudioVersion} — {r.VisualStudioPath}"));
        r.Items.Add(new(Loc.T("MSVC araç zinciri", "MSVC toolchain"), r.HasMsvc ? CheckState.Ready : CheckState.Error,
            r.HasMsvc ? Loc.T("Uygun (VC.Tools.x86.x64)", "Available (VC.Tools.x86.x64)") : Loc.T("Bulunamadı: Visual Studio Installer'da 'C++ ile oyun geliştirme' iş yükünü ekleyin.", "Missing: add the 'Game development with C++' workload.")));

        r.WindowsSdks = ReadWindowsSdks();
        r.Items.Add(new("Windows SDK", r.WindowsSdks.Count > 0 ? CheckState.Ready : CheckState.Error,
            r.WindowsSdks.Count > 0 ? string.Join(", ", r.WindowsSdks) : Loc.T("Bulunamadı", "Not found")));

        r.GitPath = FindOnPath("git.exe") ?? FindOnPath("git");
        r.Items.Add(new("Git", r.GitPath is null ? CheckState.Warning : CheckState.Ready, r.GitPath ?? Loc.T("Bulunamadı (GitHub bölümü devre dışı)", "Not found (GitHub page disabled)")));
        r.GhPath = FindOnPath("gh.exe") ?? FindOnPath("gh");
        r.Items.Add(new("GitHub CLI", r.GhPath is null ? CheckState.Warning : CheckState.Ready, r.GhPath ?? Loc.T("Yok (isteğe bağlı: Actions durumu için)", "Missing (optional: for Actions status)")));
        r.PythonPath = FindOnPath("python.exe") ?? FindOnPath("python3");
        r.Items.Add(new("Python", CheckState.Ready, r.PythonPath ?? Loc.T("Gerekmiyor: Editor betikleri Unreal'ın kendi Python'unu kullanır.", "Not required: editor scripts use Unreal's embedded Python.")));
        return r;
    }

    public static string? FindOnPath(string exe)
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in paths)
        {
            try { var f = Path.Combine(p.Trim('"'), exe); if (File.Exists(f)) return f; } catch (ArgumentException) { }
        }
        return null;
    }

    private static string ReadCpuName()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                if (k?.GetValue("ProcessorNameString") is string s) return s.Trim();
            }
            catch (Exception) { }
        }
        return RuntimeInformation.ProcessArchitecture.ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    private static long TotalRamBytes()
    {
        if (!OperatingSystem.IsWindows()) return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        var m = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref m) ? (long)m.ullTotalPhys : 0;
    }

    private static IEnumerable<(string Name, long Vram)> ReadGpus()
    {
        var list = new List<(string, long)>();
        if (!OperatingSystem.IsWindows()) return list;
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (cls is null) return list;
            foreach (var sub in cls.GetSubKeyNames().Where(n => n.All(char.IsDigit)))
            {
                using var k = cls.OpenSubKey(sub);
                if (k?.GetValue("DriverDesc") is not string name) continue;
                long vram = k.GetValue("HardwareInformation.qwMemorySize") switch
                {
                    long l => l,
                    byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
                    byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
                    int i => (uint)i,
                    _ => 0,
                };
                if (!list.Any(x => x.Item1 == name)) list.Add((name, vram));
            }
        }
        catch (Exception) { }
        return list;
    }

    private static void ProbeVisualStudio(SystemReport r)
    {
        var vswhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (!File.Exists(vswhere)) return;
        try
        {
            string Run(string args)
            {
                var psi = new ProcessStartInfo(vswhere, args) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = Process.Start(psi)!;
                var o = p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                return o;
            }
            using (var all = JsonDocument.Parse(Run("-products * -latest -format json -utf8")))
                foreach (var e in all.RootElement.EnumerateArray())
                {
                    r.VisualStudioPath = e.GetProperty("installationPath").GetString();
                    r.VisualStudioVersion = e.TryGetProperty("displayName", out var d) ? d.GetString() : e.GetProperty("installationVersion").GetString();
                }
            using var msvc = JsonDocument.Parse(Run("-products * -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -format json -utf8"));
            r.HasMsvc = msvc.RootElement.GetArrayLength() > 0;
        }
        catch (Exception) { }
    }

    private static List<string> ReadWindowsSdks()
    {
        var res = new List<string>();
        if (!OperatingSystem.IsWindows()) return res;
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows Kits\Installed Roots");
            if (k?.GetValue("KitsRoot10") is string root)
            {
                var inc = Path.Combine(root, "Include");
                if (Directory.Exists(inc))
                    res.AddRange(Directory.GetDirectories(inc).Select(Path.GetFileName).Where(n => n!.StartsWith("10.")).Select(n => n!).OrderDescending());
            }
        }
        catch (Exception) { }
        return res;
    }
}
