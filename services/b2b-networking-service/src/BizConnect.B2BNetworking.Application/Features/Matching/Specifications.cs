using System.Globalization;
using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Compares the measured specifications written in two posts' titles and "Quy cách" fields: grammage, length, mass,
/// volume, power and layer count, converted to one unit per kind ("1,4 m" = "140 cm"), with ranges and limits
/// ("120-200gsm", "dày tối thiểu 3 mm"). The AI only judges the product itself, so a different size of the same
/// product is reported here instead of rejected. Only kinds that both posts state are compared; percentages, money,
/// durations and rates ("g/10 phút", "đ/kg") are not, since one post's 8% or 10 g can measure something else.
/// </summary>
public static class Specifications
{
    public const string Code = "SPEC";

    private sealed record Unit(string Kind, double Factor);

    /// <summary>A stated value as an interval in the kind's base unit, with the text it was read from.</summary>
    private sealed record Measure(string Kind, double Low, double High, string Text);

    private static readonly Dictionary<string, Unit> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gsm"] = new("GRAMMAGE", 1), ["g/m2"] = new("GRAMMAGE", 1), ["g/m²"] = new("GRAMMAGE", 1), ["gram/m2"] = new("GRAMMAGE", 1),
        ["µm"] = new("LENGTH", 1e-6), ["micron"] = new("LENGTH", 1e-6), ["mic"] = new("LENGTH", 1e-6),
        ["mm"] = new("LENGTH", 1e-3), ["cm"] = new("LENGTH", 1e-2), ["m"] = new("LENGTH", 1), ["mét"] = new("LENGTH", 1),
        ["inch"] = new("LENGTH", 0.0254),
        ["mg"] = new("MASS", 1e-3), ["g"] = new("MASS", 1), ["gr"] = new("MASS", 1), ["gam"] = new("MASS", 1),
        ["kg"] = new("MASS", 1e3), ["tạ"] = new("MASS", 1e5), ["tấn"] = new("MASS", 1e6),
        ["ml"] = new("VOLUME", 1), ["l"] = new("VOLUME", 1e3), ["lít"] = new("VOLUME", 1e3), ["lit"] = new("VOLUME", 1e3),
        ["w"] = new("POWER", 1), ["kw"] = new("POWER", 1e3),
        ["lớp"] = new("LAYERS", 1),
    };

    private static readonly Dictionary<string, string> Names = new()
    {
        ["GRAMMAGE"] = "định lượng", ["LENGTH"] = "kích thước", ["MASS"] = "khối lượng", ["VOLUME"] = "dung tích",
        ["POWER"] = "công suất", ["LAYERS"] = "số lớp",
    };

    // Longer spellings first so "kg" is not read as "g", "mm" as "m" or "gsm" as "g".
    private static readonly string UnitPattern = string.Join('|', Units.Keys.OrderByDescending(x => x.Length).Select(Regex.Escape));
    private const string Number = @"\d+(?:[.,]\d+)*";

    // "dưới 8 mm", "120-200gsm", "từ 1,2 đến 1,6 m". A unit followed by "/" is a rate (g/10 phút), except grammage.
    private static readonly Regex Value = new(
        $@"(?<![\p{{L}}\p{{N}}.,])(?:(?<cmp>tối thiểu|tối đa|dưới|trên|từ|>=|<=|≥|≤|<|>)\s*)?(?<a>{Number})" +
        $@"(?:\s*(?:-|–|~|đến|tới)\s*(?<b>{Number}))?\s*(?<unit>{UnitPattern})(?![\p{{L}}\p{{N}}])(?!\s*/(?!m))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // "25x30 cm", "1100x1100x150 mm": every side of a size, in the size's unit.
    private static readonly Regex Size = new(
        $@"(?<![\p{{L}}\p{{N}}.,])(?<a>{Number})\s*[x×*]\s*(?<b>{Number})(?:\s*[x×*]\s*(?<c>{Number}))?\s*(?<unit>{UnitPattern})(?![\p{{L}}\p{{N}}])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// SPEC when both posts state a measure of the same kind: MET when every such kind has overlapping values,
    /// NOT_MET naming the kinds that differ. Null when there is nothing to compare, as for a missing minimum order.
    /// </summary>
    public static TradeCondition? Compare(string? myTitle, string? mySpecification, string? theirTitle, string? theirSpecification)
    {
        var mine = Read(myTitle, mySpecification).GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => x.ToArray());
        var theirs = Read(theirTitle, theirSpecification).GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => x.ToArray());
        var kinds = mine.Keys.Where(theirs.ContainsKey).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (kinds.Length == 0) return null;
        var differing = kinds.Where(kind => !mine[kind].Any(a => theirs[kind].Any(b => Overlap(a, b)))).ToArray();
        string Describe(string kind) =>
            $"{Names[kind]} bạn ghi {Join(mine[kind])}, đối tác ghi {Join(theirs[kind])}";
        return differing.Length == 0
            ? new(Code, TradeConditions.Met, "Quy cách đo được khớp: " + string.Join("; ", kinds.Select(Describe)) + ".")
            : new(Code, TradeConditions.NotMet, "Quy cách khác: " + string.Join("; ", differing.Select(Describe)) + ".");
    }

    private static string Join(IEnumerable<Measure> measures) => string.Join(", ", measures.Select(x => x.Text).Distinct());

    private static bool Overlap(Measure a, Measure b)
    {
        // Values written with rounding ("1,5 m" and "150 cm") must still meet.
        var tolerance = 1e-9 * Math.Max(1, Math.Max(Math.Abs(a.High), Math.Abs(b.High)));
        return a.Low <= b.High + tolerance && b.Low <= a.High + tolerance;
    }

    private static List<Measure> Read(string? title, string? specification)
    {
        var text = $"{title}\n{specification}";
        var result = new List<Measure>();
        foreach (Match match in Size.Matches(text))
        {
            var unit = Units[match.Groups["unit"].Value];
            foreach (var side in new[] { "a", "b", "c" }.Where(x => match.Groups[x].Success))
                if (Parse(match.Groups[side].Value) is { } value)
                    result.Add(new(unit.Kind, value * unit.Factor, value * unit.Factor, match.Value.Trim()));
        }
        // Sizes are read once; their numbers must not be read again as single values.
        var rest = Size.Replace(text, " ");
        foreach (Match match in Value.Matches(rest))
        {
            var unit = Units[match.Groups["unit"].Value];
            if (Parse(match.Groups["a"].Value) is not { } first) continue;
            var second = match.Groups["b"].Success ? Parse(match.Groups["b"].Value) : null;
            var (low, high) = (first * unit.Factor, (second ?? first) * unit.Factor);
            if (low > high) (low, high) = (high, low);
            switch (match.Groups["cmp"].Value.ToLowerInvariant())
            {
                case "dưới" or "tối đa" or "<" or "<=" or "≤" when second is null: low = 0; break;
                case "trên" or "tối thiểu" or ">" or ">=" or "≥" or "từ" when second is null: high = double.PositiveInfinity; break;
            }
            result.Add(new(unit.Kind, low, high, match.Value.Trim()));
        }
        return result;
    }

    /// <summary>"1,4" and "1.4" are decimals; "12.000" groups thousands, as in Vietnamese amounts.</summary>
    private static double? Parse(string value)
    {
        var text = Regex.IsMatch(value, @"^\d{1,3}(?:\.\d{3})+$") ? value.Replace(".", "") : value.Replace(',', '.');
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}
