using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Partner ranking without the AI Service, used while it is off, unreachable, too slow or answering invalid data.
/// It compares the product words of the subject (title and specification first, description far less) with each
/// candidate's opposite post. A word used by many posts of the association (delivery, VAT, quality…) weighs little and
/// cannot make a pair on its own: a pair needs a shared, distinctive product word, and a known category conflict
/// excludes it. Candidates are the context's own, so membership, association scope, exclusions and post validity were
/// already applied; nothing here reads the database. Results are labelled <see cref="ScoreKind"/>, never as AI-verified.
/// </summary>
public static class BasicMatching
{
    public const string ScoreKind = "BASIC_KEYWORD";
    public const string RankingMethod = "BASIC_KEYWORD";
    /// <summary>Below this share of the subject's weighted product words a post is not offered.</summary>
    public const double MinScore = 0.35;
    private const double LeafBonus = 0.2;
    private const double PhraseWeight = 1.5;
    private const double DescriptionWeight = 0.3;
    private const double DescriptionHitWeight = 0.5;

    // Function words and the trade verbs every post uses; product words are left to the frequency weighting.
    private static readonly HashSet<string> StopWords =
    [
        "va", "cua", "cho", "cac", "co", "duoc", "theo", "voi", "tu", "trong", "la", "mot", "nhung", "nay", "do", "de", "khi",
        "tai", "ve", "hoac", "nhu", "se", "da", "dang", "can", "mua", "ban", "tim", "nha", "cung", "cap", "san", "pham",
        "loai", "the", "and", "for", "of", "with", "to", "from", "by", "on", "at", "an", "or", "buy", "sell", "need",
        "want", "supply", "supplier", "product", "products",
    ];

    public static AiMatchingResult Rank(MatchingContext context)
    {
        var subject = context.Subject;
        var empty = new AiMatchingResult(context.TenantId, subject.SubjectType, subject.SubjectId, []);
        var opposite = subject.Classification switch { "BUY" => "SELL", "SELL" => "BUY", _ => null };
        var product = Terms($"{subject.Title} {subject.Trade?.Specification}");
        if (opposite is null || product.Count == 0) return empty;

        var posts = context.Candidates.SelectMany(company => (company.Posts ?? []).Where(post => post.Direction == opposite)
            .Select(post => new Candidate(company.CompanyId, post, Terms($"{post.Title} {post.Trade?.Specification}"), Terms(post.Description))))
            .ToArray();
        if (posts.Length == 0) return empty;

        // How many opposite posts use each word: frequent words are boilerplate, rare ones identify the product.
        var frequency = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var post in posts)
            foreach (var term in post.Product.Concat(post.Description).Distinct())
                frequency[term] = frequency.GetValueOrDefault(term) + 1;
        double Weight(string term) => (term.Contains(' ') ? PhraseWeight : 1.0) *
            (Math.Log((posts.Length + 1.0) / (frequency.GetValueOrDefault(term) + 1.0)) + 1.0);
        bool Distinctive(string term) => posts.Length < 4 || frequency.GetValueOrDefault(term) * 2 <= posts.Length;

        var described = Terms(subject.Description);
        described.ExceptWith(product);
        var total = product.Sum(Weight) + described.Sum(term => DescriptionWeight * Weight(term));

        var best = new Dictionary<Guid, (double Score, MatchingPost Post)>();
        foreach (var candidate in posts)
        {
            if (CategoryConflict(subject, candidate.Post)) continue;
            double hit = 0;
            var productHit = false;
            foreach (var term in product)
            {
                if (candidate.Product.Contains(term)) { hit += Weight(term); productHit |= Distinctive(term); }
                else if (candidate.Description.Contains(term)) hit += DescriptionHitWeight * Weight(term);
            }
            if (!productHit) continue;
            foreach (var term in described)
                if (candidate.Product.Contains(term) || candidate.Description.Contains(term)) hit += DescriptionWeight * Weight(term);
            var sameLeaf = subject.CategoryCode is not null && subject.CategoryCode == candidate.Post.CategoryCode;
            var score = Math.Min(1.0, hit / total + (sameLeaf ? LeafBonus : 0));
            if (score < MinScore) continue;
            // A company is offered through its best post; ties keep the lower post id, so reruns are stable.
            if (!best.TryGetValue(candidate.CompanyId, out var current) || score > current.Score ||
                score == current.Score && candidate.Post.BusinessNeedId.CompareTo(current.Post.BusinessNeedId) < 0)
                best[candidate.CompanyId] = (score, candidate.Post);
        }

        var items = best.OrderByDescending(x => x.Value.Score).ThenBy(x => x.Key).Take(context.TopK)
            .Select((x, index) => new AiCompanyRecommendation(x.Key, index + 1, Math.Round(x.Value.Score, 4), null, null,
                ScoreKind, x.Value.Post.BusinessNeedId, x.Value.Post.SourceVersion))
            .ToArray();
        return empty with { Items = items };
    }

    /// <summary>Different known product groups: different leaves under different (or unknown) parents.</summary>
    private static bool CategoryConflict(MatchingSubject subject, MatchingPost post) =>
        subject.CategoryCode is { } leaf && post.CategoryCode is { } other && leaf != other &&
        (subject.ParentCategoryCode is null || post.ParentCategoryCode is null || subject.ParentCategoryCode != post.ParentCategoryCode);

    /// <summary>Lower-case words without Vietnamese marks, plus adjacent word pairs ("muc in" is not "muc ong").</summary>
    public static HashSet<string> Terms(string? text)
    {
        var words = Regex.Matches(Fold(text ?? ""), "[a-z0-9]+").Select(x => x.Value)
            .Where(x => x.Length >= 2 && !StopWords.Contains(x)).ToArray();
        var terms = new HashSet<string>(words, StringComparer.Ordinal);
        for (var i = 1; i < words.Length; i++) terms.Add(words[i - 1] + " " + words[i]);
        return terms;
    }

    private static string Fold(string text)
    {
        var decomposed = text.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(c);
        return folded.ToString();
    }

    private sealed record Candidate(Guid CompanyId, MatchingPost Post, HashSet<string> Product, HashSet<string> Description);
}
