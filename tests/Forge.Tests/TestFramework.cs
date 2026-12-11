using System.Diagnostics;
using System.Reflection;
using System.Security;
using System.Text;

namespace Forge.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute(string category = "Unit") : Attribute
{
    public string Category { get; } = category;
}

public sealed class AssertException(string m) : Exception(m);

public static class Assert
{
    public static void True(bool c, string? msg = null) { if (!c) throw new AssertException(msg ?? "Beklenen: true"); }
    public static void False(bool c, string? msg = null) { if (c) throw new AssertException(msg ?? "Beklenen: false"); }
    public static void Equal<T>(T expected, T actual, string? msg = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new AssertException($"{msg} Beklenen: <{expected}> Gerçek: <{actual}>".Trim());
    }
    public static void Contains(string needle, string hay, string? msg = null) { if (!hay.Contains(needle)) throw new AssertException(msg ?? $"'{needle}' bulunamadı"); }
    public static void DoesNotContain(string needle, string hay, string? msg = null) { if (hay.Contains(needle)) throw new AssertException(msg ?? $"'{needle}' bulunmamalıydı"); }
    public static T Throws<T>(Action a) where T : Exception
    {
        try { a(); }
        catch (T ex) { return ex; }
        catch (Exception ex) { throw new AssertException($"Beklenen {typeof(T).Name}, gelen {ex.GetType().Name}: {ex.Message}"); }
        throw new AssertException($"Beklenen {typeof(T).Name} atılmadı");
    }
    public static async Task<T> ThrowsAsync<T>(Func<Task> a) where T : Exception
    {
        try { await a(); }
        catch (T ex) { return ex; }
        catch (Exception ex) { throw new AssertException($"Beklenen {typeof(T).Name}, gelen {ex.GetType().Name}: {ex.Message}"); }
        throw new AssertException($"Beklenen {typeof(T).Name} atılmadı");
    }
}

public static class TempDir
{
    public static string Create()
    {
        var d = Path.Combine(Path.GetTempPath(), "forge-tests", Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(d);
        return d;
    }
}

public static class Runner
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Contains("--unreal-e2e")) return await UnrealE2E.RunAsync(args);
        if (args.FirstOrDefault(a => a.StartsWith("--generate-sample=")) is { } gs) return UnrealE2E.GenerateSample(gs["--generate-sample=".Length..]);
        var filter = args.FirstOrDefault(a => !a.StartsWith("--"));
        var junit = args.FirstOrDefault(a => a.StartsWith("--junit="))?[8..] ?? "test-results.xml";
        var tests = typeof(Runner).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Select(m => (Method: m, Attr: m.GetCustomAttribute<TestAttribute>()))
            .Where(x => x.Attr is not null)
            .Where(x => filter is null || $"{x.Method.DeclaringType!.Name}.{x.Method.Name}".Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Method.DeclaringType!.Name).ThenBy(x => x.Method.Name).ToList();

        var results = new List<(string Name, string Cat, bool Ok, string? Err, double Sec)>();
        foreach (var (m, attr) in tests)
        {
            var name = $"{m.DeclaringType!.Name}.{m.Name}";
            var sw = Stopwatch.StartNew();
            try
            {
                var r = m.Invoke(null, null);
                if (r is Task t) await t;
                results.Add((name, attr!.Category, true, null, sw.Elapsed.TotalSeconds));
                Console.WriteLine($"  ✓ {name} ({sw.ElapsedMilliseconds} ms)");
            }
            catch (Exception ex)
            {
                var inner = ex is TargetInvocationException tie ? tie.InnerException! : ex;
                results.Add((name, attr!.Category, false, inner.ToString(), sw.Elapsed.TotalSeconds));
                Console.WriteLine($"  ✗ {name}\n      {inner.GetType().Name}: {inner.Message}");
            }
        }
        int failed = results.Count(r => !r.Ok);
        Console.WriteLine();
        Console.WriteLine($"Toplam {results.Count}, başarılı {results.Count - failed}, başarısız {failed}");
        Console.WriteLine("Not: Bu testler Unreal Engine GEREKTİRMEYEN çekirdek mantığı doğrular. Gerçek Editor/derleme testleri ayrı raporlanır.");

        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine($"<testsuite name=\"Forge.Core (Unreal gerektirmeyen)\" tests=\"{results.Count}\" failures=\"{failed}\" time=\"{results.Sum(r => r.Sec):F2}\">");
        foreach (var r in results)
        {
            sb.Append($"  <testcase classname=\"{r.Cat}\" name=\"{SecurityElement.Escape(r.Name)}\" time=\"{r.Sec:F3}\"");
            if (r.Ok) sb.AppendLine(" />");
            else sb.AppendLine($"><failure>{SecurityElement.Escape(r.Err)}</failure></testcase>");
        }
        sb.AppendLine("</testsuite>");
        File.WriteAllText(junit, sb.ToString());
        return failed;
    }
}
