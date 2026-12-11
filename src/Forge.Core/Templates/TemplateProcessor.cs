using System.Text;

namespace Forge.Core.Templates;

/// <summary>
/// Şablon dosyalarını işler.
///  • {{TOKEN}} → değer
///  • "// @forge-if a,b" / "// @forge-if !a" / "// @forge-else" / "// @forge-endif" satırları:
///    koşul modül listesine göre değerlendirilir, işaret satırları çıktıya yazılmaz.
/// Unreal Header Tool özel #if bloklarını desteklemediği için koşullar C++ önişlemcisine değil buraya bırakılır.
/// </summary>
public static class TemplateProcessor
{
    public static string Process(string template, IReadOnlyDictionary<string, string> tokens, IReadOnlySet<string> enabled)
    {
        var output = new StringBuilder();
        var stack = new Stack<(bool parentActive, bool condition, bool inElse)>();
        bool active = true;
        int lineNo = 0;
        using var reader = new StringReader(template);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNo++;
            var t = line.Trim();
            if (t.StartsWith("// @forge-if ", StringComparison.Ordinal) || t.StartsWith("# @forge-if ", StringComparison.Ordinal))
            {
                var expr = t[(t.IndexOf("@forge-if ", StringComparison.Ordinal) + 10)..].Trim();
                bool cond = Evaluate(expr, enabled);
                stack.Push((active, cond, false));
                active = active && cond;
                continue;
            }
            if (t is "// @forge-else" or "# @forge-else")
            {
                if (stack.Count == 0) throw new FormatException($"@forge-else eşleşmiyor (satır {lineNo})");
                var top = stack.Pop();
                if (top.inElse) throw new FormatException($"Çift @forge-else (satır {lineNo})");
                stack.Push((top.parentActive, top.condition, true));
                active = top.parentActive && !top.condition;
                continue;
            }
            if (t is "// @forge-endif" or "# @forge-endif")
            {
                if (stack.Count == 0) throw new FormatException($"@forge-endif eşleşmiyor (satır {lineNo})");
                active = stack.Pop().parentActive;
                continue;
            }
            if (!active) continue;
            output.Append(ReplaceTokens(line, tokens)).Append('\n');
        }
        if (stack.Count != 0) throw new FormatException("Kapanmamış @forge-if bloğu.");
        return output.ToString();
    }

    /// <summary>"a,b" = hepsi; "a|b" = herhangi; "!a" = değil.</summary>
    internal static bool Evaluate(string expr, IReadOnlySet<string> enabled)
    {
        if (expr.Contains('|')) return expr.Split('|').Any(p => Evaluate(p.Trim(), enabled));
        if (expr.Contains(',')) return expr.Split(',').All(p => Evaluate(p.Trim(), enabled));
        return expr.StartsWith('!') ? !enabled.Contains(expr[1..].Trim()) : enabled.Contains(expr);
    }

    public static string ReplaceTokens(string s, IReadOnlyDictionary<string, string> tokens)
    {
        if (!s.Contains("{{", StringComparison.Ordinal)) return s;
        var sb = new StringBuilder(s);
        foreach (var kv in tokens) sb.Replace("{{" + kv.Key + "}}", kv.Value);
        var r = sb.ToString();
        int i = r.IndexOf("{{", StringComparison.Ordinal);
        if (i >= 0)
        {
            int j = r.IndexOf("}}", i, StringComparison.Ordinal);
            if (j > i && r[(i + 2)..j].All(c => char.IsAsciiLetterUpper(c) || c == '_'))
                throw new KeyNotFoundException($"Tanımsız şablon değişkeni: {r[i..(j + 2)]}");
        }
        return r;
    }
}
