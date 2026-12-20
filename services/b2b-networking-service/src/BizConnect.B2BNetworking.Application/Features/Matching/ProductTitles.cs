using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// The traded item named by post titles, and the category rule shared with the AI Service
/// (product_relevance.category_compatible, other_category and titles_share_item): a post may be filed under another
/// category of the same parent group only when its title names the same item as the subject's.
/// </summary>
public static class ProductTitles
{
    // Words that say what the poster does rather than what is traded ("cần mua", "thu mua", "nhận làm", "dịch vụ"),
    // removed before accents are, so "thuê" never removes "thuế". Same list as the AI Service.
    private static readonly HashSet<string> Filler =
    [
        "cần", "mua", "bán", "thuê", "tìm", "nhận", "làm", "thu", "cung", "cấp", "dịch", "vụ", "cho", "và", "của", "các",
        "loại", "có", "theo", "đặt", "chuyên", "giá", "tốt", "số", "lượng", "lớn",
    ];

    private static readonly Regex VietnameseMark = new("[ăâđêôơưàáảãạằắẳẵặầấẩẫậèéẻẽẹềếểễệìíỉĩịòóỏõọồốổỗộờớởỡợùúủũụừứửữựỳýỷỹỵ]");

    // One spelling for words posts use interchangeably (marks removed): regional synonyms, borrowed English and
    // shorthand. Same table as the AI Service's TITLE_SYNONYMS; it only lets more pairs through the title rule.
    private static readonly (string[] Phrase, string[] Canonical)[] Synonyms =
    [
        (["dieu", "hoa"], ["may", "lanh"]),
        (["forklift"], ["xe", "nang"]),
        (["trucking"], ["van", "chuyen"]),
        (["cont"], ["container"]),
        (["ko"], ["khong"]),
        (["khg"], ["khong"]),
    ];

    /// <summary>
    /// A title's item words without marks: filler, one-letter words and words with digits left out, synonyms
    /// written one way ("điều hòa" as "máy lạnh").
    /// </summary>
    public static string[] Words(string? title) => Canonical(
        Regex.Matches((title ?? "").ToLowerInvariant(), @"[\p{L}\p{M}\p{N}]+").Select(x => x.Value.Normalize(NormalizationForm.FormC))
            .Where(x => !Filler.Contains(x) && x.Length > 1 && !x.Any(char.IsDigit)).Select(Fold).ToArray());

    private static string[] Canonical(string[] words)
    {
        var result = new List<string>(words.Length);
        for (var i = 0; i < words.Length;)
        {
            var synonym = Synonyms.FirstOrDefault(x => i + x.Phrase.Length <= words.Length && words.AsSpan(i, x.Phrase.Length).SequenceEqual(x.Phrase));
            if (synonym.Phrase is null) { result.Add(words[i++]); continue; }
            result.AddRange(synonym.Canonical);
            i += synonym.Phrase.Length;
        }
        return [.. result];
    }

    // "<item> cho / dùng cho / đựng <other item>": the first item is made for the second one. Same as the AI Service.
    private static readonly Regex AccessoryTitle =
        new(@"^(?<part>.+?)\s+(?:dùng cho|dành cho|lắp cho|thay cho|để đựng|cho|đựng)\s+(?<host>.+)$");

    /// <summary>
    /// Whether one title offers something for the other's item rather than the item ("Pin AA cho chuột không dây" for
    /// "chuột máy tính không dây", "Bao PP đựng gạo" for "gạo ST25"): the words after "cho"/"đựng" name the other's
    /// item and none before them does. When both titles have the pattern, their parts are compared.
    /// Same rule as the AI Service's accessory_mismatch.
    /// </summary>
    public static bool AccessoryMismatch(string? first, string? second)
    {
        foreach (var (title, other) in new[] { (first ?? "", second ?? ""), (second ?? "", first ?? "") })
        {
            var match = AccessoryTitle.Match(title.Normalize(NormalizationForm.FormC).ToLowerInvariant());
            if (!match.Success) continue;
            var otherMatch = AccessoryTitle.Match(other.Normalize(NormalizationForm.FormC).ToLowerInvariant());
            var otherItem = otherMatch.Success ? otherMatch.Groups["part"].Value : other;
            if (ShareWord(other, match.Groups["host"].Value) && !ShareWord(otherItem, match.Groups["part"].Value)) return true;
        }
        return false;
    }

    private static bool ShareWord(string first, string second) =>
        Words(first).Intersect(Words(second)).Any() || Codes(first).Overlaps(Codes(second));

    /// <summary>
    /// Whether two titles share their item: a product code ("gạo ST25" and "gạo thơm ST25", "cáp CVV" and "dây CVV"),
    /// an ordered word pair at most one word apart ("hạt nhựa PP" and "hạt PP homo" share "hạt … PP"), or the single
    /// item word of a one-word title. Accents are ignored.
    /// </summary>
    public static bool ShareItem(string? first, string? second)
    {
        if (Codes(first).Overlaps(Codes(second))) return true;
        var (a, b) = (Words(first), Words(second));
        if (a.Length == 0 || b.Length == 0) return true;
        if (a.Length == 1 || b.Length == 1) return a.Intersect(b).Any();
        return Pairs(a).Overlaps(Pairs(b));
    }

    /// <summary>
    /// <see cref="ShareItem"/> for two Vietnamese titles. A title without Vietnamese marks may be English or unaccented,
    /// so it is not judged here (true). Same rule as the AI Service's product check before its model.
    /// </summary>
    public static bool Related(string? first, string? second) =>
        !VietnameseMark.IsMatch((first ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant())
        || !VietnameseMark.IsMatch((second ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant())
        || ShareItem(first, second);

    // Upper-case words naming a place, an invoice or a document, and area/volume units, are not product codes.
    private static readonly HashSet<string> NotCodes = ["vat", "hcm", "tphcm", "hn", "cod", "co", "cq", "b2b", "tnhh"];
    private static readonly Regex Token = new(@"[\p{L}\p{N}]+(?:-[\p{L}\p{N}]+)*");
    private static readonly Regex CodeShape = new("^[A-Za-z][A-Za-z0-9-]*[A-Za-z0-9]$");
    private static readonly Regex AreaUnit = new("^(?:mm|cm|dm|km|m)[23]$");

    /// <summary>
    /// The product codes of a title, lower-cased: a word of Latin letters and digits starting with a letter ("ST25",
    /// "SS400", "PCB40", "LBP2900"; also written "st25"), or an upper-case abbreviation ("CVV", "MDF", "PP") unless the
    /// whole title is upper case. Measures start with a digit ("150gsm", "5kg", "3x2") and are not codes.
    /// Same rule as the AI Service's title_codes.
    /// </summary>
    public static HashSet<string> Codes(string? title)
    {
        var text = (title ?? "").Normalize(NormalizationForm.FormC);
        var shouting = !text.Any(char.IsLower);
        var codes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in Token.Matches(text).Select(x => x.Value).Where(x => CodeShape.IsMatch(x)))
        {
            var code = word.ToLowerInvariant();
            if (NotCodes.Contains(code) || Filler.Contains(code) || AreaUnit.IsMatch(code)) continue;
            if (word.Any(char.IsDigit) || word.All(c => !char.IsLetter(c) || char.IsUpper(c)) && !shouting) codes.Add(code);
        }
        return codes;
    }

    /// <summary>
    /// Whether two titles' grade codes agree: when both name a grade, they must share one ("hạt nhựa PP" is not
    /// "hạt nhựa HDPE", "cáp CVV" is not "cáp CXV"); a title without a code is not judged. Only the keyword fallback
    /// uses it, since it cannot otherwise tell two grades of the same item apart.
    /// </summary>
    public static bool GradesAgree(string? first, string? second)
    {
        var (a, b) = (Codes(first), Codes(second));
        return a.Count == 0 || b.Count == 0 || a.Overlaps(b);
    }

    /// <summary>
    /// Whether a post's category admits it for the subject: the same category, another category of the same parent
    /// group, or missing metadata under a compatible parent. A neighbouring category also needs <see cref="ShareItem"/>.
    /// </summary>
    public static bool CategoryAdmits(MatchingSubject subject, MatchingPost post)
    {
        if (subject.CategoryCode is { } leaf && post.CategoryCode is { } other)
            return leaf == other || subject.ParentCategoryCode is { } group && post.ParentCategoryCode == group
                && ShareItem(subject.Title, post.Title);
        if (subject.ParentCategoryCode is { } parent && post.ParentCategoryCode is { } theirs) return parent == theirs;
        return true;
    }

    private static HashSet<string> Pairs(string[] words)
    {
        var pairs = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < words.Length; i++)
            for (var j = i + 1; j < Math.Min(words.Length, i + 3); j++)
                pairs.Add(words[i] + " " + words[j]);
        return pairs;
    }

    private static string Fold(string word)
    {
        var decomposed = word.Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(c);
        return folded.ToString();
    }
}
