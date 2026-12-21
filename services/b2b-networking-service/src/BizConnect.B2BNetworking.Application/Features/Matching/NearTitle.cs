using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>Recover one typing error only when the rest of a specific title agrees.</summary>
internal static class NearTitle
{
    private static readonly Regex Word = new("[a-z]+", RegexOptions.NonBacktracking);

    public static bool IsSingleTypo(string first, string second)
    {
        if (first == second || Math.Abs(first.Length - second.Length) > 1
            || first.Length is < 9 or > 160 || second.Length is < 9 or > 160
            || first.Any(char.IsDigit) || second.Any(char.IsDigit)) return false;

        var a = BasicMatching.Fold(first);
        var b = BasicMatching.Fold(second);
        if (a == b || !OneEdit(a, b)) return false;
        var left = Word.Matches(a);
        var right = Word.Matches(b);
        if (left.Count < 3 || left.Count != right.Count) return false;
        var differences = 0;
        for (var i = 0; i < left.Count; i++)
        {
            if (left[i].Value == right[i].Value) continue;
            // Never substitute short material names (e.g. "gao" and "go").
            if (Math.Max(left[i].Length, right[i].Length) < 4 || ++differences > 1) return false;
        }
        return differences == 1 && TrigramDice(a, b) >= 0.60;
    }

    private static bool OneEdit(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        if (a.Length < b.Length) return OneEdit(b, a);
        var i = a.CommonPrefixLength(b);
        if (i == b.Length) return a.Length == b.Length + 1;
        if (a.Length != b.Length) return a[(i + 1)..].SequenceEqual(b[i..]);
        if (a[(i + 1)..].SequenceEqual(b[(i + 1)..])) return true;
        return i + 1 < b.Length && a[i] == b[i + 1] && a[i + 1] == b[i]
            && a[(i + 2)..].SequenceEqual(b[(i + 2)..]);
    }

    private static double TrigramDice(string first, string second)
    {
        static HashSet<string> Grams(string text)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i + 3 <= text.Length; i++) result.Add(text.Substring(i, 3));
            return result;
        }

        var a = Grams(first);
        var b = Grams(second);
        return 2.0 * a.Count(b.Contains) / (a.Count + b.Count);
    }
}
