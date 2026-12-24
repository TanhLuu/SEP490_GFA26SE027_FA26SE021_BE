using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Offline ranking over opposite posts from the already scoped candidate pool.
/// Require product evidence before using BM25 to refine weighted coverage.
/// Keep only the strongest post per company, without labelling it as AI-verified.
/// </summary>
public static class BasicMatching
{
    public const string ScoreKind = "BASIC_KEYWORD";
    public const string RankingMethod = "BASIC_KEYWORD";
    /// <summary>Below this share of the subject's weighted product words a post is not offered.</summary>
    public const double MinScore = 0.35;
    private const double RelevanceWeight = 0.2;
    private const double TypoCoverage = 0.75;
    private const double LeafBonus = 0.2;
    private const double PhraseWeight = 1.5;
    private const double SpecificationWeight = 0.5;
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
        // The title names the product; a specification mostly adds sizes that a similar offer may state differently.
        var subjectName = ProductTitles.ItemName(subject.Title);
        var title = ProductTerms(subjectName);
        var specification = Terms(subject.Trade?.Specification);
        specification.ExceptWith(title);
        var product = title.Concat(specification).ToHashSet(StringComparer.Ordinal);
        if (opposite is null || product.Count == 0) return empty;

        if (ProductTitles.HasControlInstruction(subject.Title) || ProductTitles.HasControlInstruction(subject.Description)
            || ProductTitles.Excludes(subject.Description, subject.Title))
            return empty;

        // Reuse normalized text only within this request. Specifications can differ for identical titles.
        var products = new Dictionary<(string Title, string? Spec), (string Name, HashSet<string> Terms)>();
        var posts = context.Candidates.SelectMany(company => (company.Posts ?? []).Where(post => post.Direction == opposite)
            .Select(post =>
            {
                var key = (post.Title, Spec: post.Trade?.Specification);
                if (!products.TryGetValue(key, out var normalized))
                {
                    var name = ProductTitles.ItemName(post.Title);
                    products[key] = normalized = (name, ProductTerms(name, key.Spec));
                }
                return new Candidate(company.CompanyId, post, normalized.Name, normalized.Terms, Terms(post.Description));
            }))
            .ToArray();
        if (posts.Length == 0) return empty;

        // How many opposite posts use each word: frequent words are boilerplate, rare ones identify the product.
        var frequency = new Dictionary<string, int>(StringComparer.Ordinal);
        var described = Terms(subject.Description);
        described.ExceptWith(product);
        var queryTerms = product.Concat(described).ToHashSet(StringComparer.Ordinal);
        foreach (var post in posts)
        {
            foreach (var term in post.Product)
                if (queryTerms.Contains(term)) frequency[term] = frequency.GetValueOrDefault(term) + 1;
            foreach (var term in post.Description)
                if (queryTerms.Contains(term) && !post.Product.Contains(term)) frequency[term] = frequency.GetValueOrDefault(term) + 1;
        }
        // The subject's own title words keep their full weight: frequent in the association does not make them boilerplate.
        double Weight(string term) => (term.Contains(' ') ? PhraseWeight : 1.0) *
            (Math.Log((posts.Length + 1.0) / ((title.Contains(term) ? 0 : frequency.GetValueOrDefault(term)) + 1.0)) + 1.0)
            * (specification.Contains(term) ? SpecificationWeight : 1.0);
        bool Distinctive(string term) => term.Split(' ').Any(word => !word.Any(char.IsDigit)) &&
            (title.Contains(term) && term.Contains(' ') || posts.Length < 4 || frequency.GetValueOrDefault(term) * 2 <= posts.Length);

        var bm25 = new Bm25(title, posts.Select(x => x.Product));
        var weights = queryTerms.ToDictionary(term => term, Weight);
        var distinctive = product.Where(Distinctive).ToHashSet(StringComparer.Ordinal);
        // Background prose may refine a match, but must never outweigh the product itself.
        var productWeight = product.Sum(Weight);
        var describedWeight = described.Sum(Weight);
        var descriptionWeight = Math.Min(DescriptionWeight, productWeight * 0.2 / Math.Max(1, describedWeight));
        var total = productWeight + descriptionWeight * describedWeight;

        var service = TradeFit.IsService(subject);
        var best = new Dictionary<Guid, ((int Tier, double Value) Key, double Score, MatchingPost Post)>();
        foreach (var candidate in posts)
        {
            double hit = 0;
            var productHit = false;
            foreach (var term in product)
            {
                if (candidate.Product.Contains(term)) { hit += weights[term]; productHit |= distinctive.Contains(term); }
                else if (candidate.Description.Contains(term)) hit += DescriptionHitWeight * weights[term];
            }
            var typo = NearTitle.IsSingleTypo(subjectName, candidate.Name);
            if (!productHit && !typo && !title.SetEquals(candidate.Product)) continue;
            foreach (var term in described)
                if (candidate.Product.Contains(term) || candidate.Description.Contains(term)) hit += descriptionWeight * weights[term];
            var sameLeaf = subject.CategoryCode is not null && subject.CategoryCode == candidate.Post.CategoryCode;
            var coverage = hit / total;
            if (typo) coverage = Math.Max(coverage, TypoCoverage);
            // A category or a high BM25 score cannot rescue insufficient product evidence.
            if (coverage + (sameLeaf ? LeafBonus : 0) < MinScore) continue;
            var (buy, sell, buyName, sellName) = subject.Classification == "BUY"
                ? (subject.Title, candidate.Post.Title, subjectName, candidate.Name)
                : (candidate.Post.Title, subject.Title, candidate.Name, subjectName);
            if (!ProductTitles.CategoryAdmits(subject, candidate.Post) || ProductTitles.IntentMismatch(buy, sell, buyName, sellName)
                || ProductTitles.HasControlInstruction(candidate.Post.Title) || ProductTitles.HasControlInstruction(candidate.Post.Description)
                || ProductTitles.PastPurchaseOnly(subject.Classification == "BUY" ? subject.Description : candidate.Post.Description, buy, sell)
                || ProductTitles.Excludes(candidate.Post.Description, candidate.Post.Title)
                || ProductTitles.Excludes(candidate.Post.Description, subject.Title)
                || ProductTitles.Excludes(subject.Description, candidate.Post.Title)
                || !ProductTitles.GradesAgree(subject.Title, candidate.Post.Title)
                || ProductTitles.AccessoryMismatch(subject.Title, candidate.Post.Title)
                || ProductTitles.DerivedMismatch(subject.Title, candidate.Post.Title)) continue;
            if (!typo && (!ProductTitles.SharesCore(subjectName, candidate.Name)
                || !ProductTitles.Related(subjectName, candidate.Name))) continue;

            var relevance = bm25.Relevance(candidate.Product);
            var score = Math.Clamp((1 - RelevanceWeight) * coverage + RelevanceWeight * relevance + (sameLeaf ? LeafBonus : 0), MinScore, 1);
            // Compare every eligible offer before selecting one per company and applying Top K.
            // Round exactly as in the persisted recommendation so re-reading keeps the same order.
            score = Math.Round(score, 4);
            var conditions = TradeConditions.Evaluate(subject.Classification, subject.Trade, subject.UnitName,
                candidate.Post, context.UnitCatalog, subject.Title);
            var key = TradeFit.RankingKey(score, conditions, service);
            if (!best.TryGetValue(candidate.CompanyId, out var current) || key.CompareTo(current.Key) > 0 ||
                key == current.Key && candidate.Post.BusinessNeedId.CompareTo(current.Post.BusinessNeedId) < 0)
                best[candidate.CompanyId] = (key, score, candidate.Post);
        }

        var items = best.OrderByDescending(x => x.Value.Key).ThenBy(x => x.Key).Take(context.TopK)
            .Select((x, index) => new AiCompanyRecommendation(x.Key, index + 1, x.Value.Score, null, null,
                ScoreKind, x.Value.Post.BusinessNeedId, x.Value.Post.SourceVersion))
            .ToArray();
        return empty with { Items = items };
    }

    // Remove trade verbs before folding accents: "cần" is a verb but "cân" is a product.
    private static HashSet<string> ProductTerms(string name, string? specification = null)
    {
        var terms = Terms(name);
        var words = ProductTitles.Words(name);
        terms.UnionWith(words);
        for (var i = 1; i < words.Length; i++) terms.Add($"{words[i - 1]} {words[i]}");
        if (!string.IsNullOrWhiteSpace(specification)) terms.UnionWith(Terms(specification));
        return terms;
    }

    /// <summary>Lower-case words without Vietnamese marks, plus adjacent word pairs ("muc in" is not "muc ong").</summary>
    public static HashSet<string> Terms(string? text)
    {
        var words = Regex.Matches(Fold(text ?? ""), "[a-z0-9]+").Select(x => x.Value)
            .Where(x => x.Length >= 2 && !StopWords.Contains(x)).ToArray();
        var terms = new HashSet<string>(words, StringComparer.Ordinal);
        for (var i = 1; i < words.Length; i++) terms.Add(words[i - 1] + " " + words[i]);
        return terms;
    }

    public static string Fold(string text)
    {
        var decomposed = text.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(c);
        return folded.ToString();
    }

    private sealed record Candidate(Guid CompanyId, MatchingPost Post, string Name, HashSet<string> Product, HashSet<string> Description);
}
