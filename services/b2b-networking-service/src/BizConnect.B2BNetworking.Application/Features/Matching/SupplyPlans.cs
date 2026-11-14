using BizConnect.B2BNetworking.Domain.Entities;
using static BizConnect.B2BNetworking.Application.Features.Matching.TradeFormat;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>One partner's share of a plan. Quantities and <paramref name="UnitPrice"/> are in the viewer's unit.</summary>
/// <param name="AvailableQuantity">What the partner offers (sourcing) or needs (distribution).</param>
/// <param name="MinOrderQuantity">The supplier's minimum order (sourcing only).</param>
/// <param name="UnitPrice">The partner's unit price or unit budget; null when it is not a unit price.</param>
/// <param name="PartAmount">Cost of this part (sourcing) or revenue from it (distribution); null when it cannot be computed.</param>
public sealed record SupplyPlanPart(Guid CompanyId, string DisplayName, int Rank, Guid BusinessNeedId, string PostTitle,
    string? Specification, string? Location, string PartnerQuantityText, decimal AvailableQuantity, decimal AllocatedQuantity,
    int SharePercent, decimal? MinOrderQuantity, string TimeStatus, string PriceStatus, decimal? UnitPrice, decimal? PartAmount);

/// <summary>
/// Advisory plan over the most relevant recommendations. Mode BUYER_SOURCING (a BUY post) combines suppliers to cover
/// the need; SELLER_DISTRIBUTION (a SELL post) spreads the offer over buyers. Status NOT_APPLICABLE (with Reason),
/// SINGLE_PARTNER (one partner alone suffices), COMBINED (covered) or PARTIAL. Nothing is ordered or reserved.
/// </summary>
public sealed record SupplyPlanView(string Mode, string Status, string? Reason, decimal? TargetQuantity, string? UnitName,
    decimal AllocatedQuantity, int CoveragePercent, int SufficientPartnerCount, IReadOnlyList<SupplyPlanPart> Parts,
    decimal? EstimatedAmount, decimal? Budget, string? AmountStatus, IReadOnlyList<string> Notes);

/// <summary>A recommendation with the related post it was matched on and its evaluated trade conditions.</summary>
public sealed record SupplyCandidate(Guid CompanyId, string DisplayName, int Rank, MatchingPost Post, IReadOnlyList<TradeCondition> Conditions);

/// <summary>
/// Builds sourcing and distribution plans. Only the <c>maxCandidates</c> most relevant recommendations are considered,
/// so a large but barely related offer is never preferred; a partner the owner dismissed has already left the list.
/// Partners in units that cannot be converted, without a quantity, or whose time window does not overlap are left out
/// (and counted in the notes). Sourcing takes the largest offers first, which needs the fewest suppliers, and respects
/// each supplier's minimum order; distribution serves buyers whose budget fits the price first. A lot price is never
/// split. Deterministic for the same input.
/// </summary>
public static class SupplyPlans
{
    public const string Sourcing = "BUYER_SOURCING", Distribution = "SELLER_DISTRIBUTION";

    /// <summary>Null when the subject is neither a BUY nor a SELL post.</summary>
    public static SupplyPlanView? Build(MatchingSubject subject, IEnumerable<SupplyCandidate> candidates,
        IReadOnlyDictionary<Guid, MatchingUnit> units, int maxCandidates) => subject.Classification switch
    {
        "BUY" => ForBuyer(subject, candidates, units, maxCandidates),
        "SELL" => ForSeller(subject, candidates, units, maxCandidates),
        _ => null
    };

    private sealed record Option(SupplyCandidate Candidate, decimal Available, decimal? MinOrder, decimal? UnitPrice,
        string TimeStatus, string PriceStatus, string QuantityText, int Order);

    private sealed class Screen
    {
        public List<Option> Options { get; } = [];
        public int OtherUnit, NoQuantity, TimeMismatch, BelowMyMinimum;
    }

    private static Screen Comparable(MatchingSubject subject, IEnumerable<SupplyCandidate> candidates,
        IReadOnlyDictionary<Guid, MatchingUnit> units, int maxCandidates, bool buyer)
    {
        var screen = new Screen();
        var mine = subject.Trade!;
        var opposite = buyer ? "SELL" : "BUY";
        foreach (var item in candidates.OrderBy(x => x.Rank).ThenBy(x => x.CompanyId.ToString("D"), StringComparer.Ordinal).Take(maxCandidates))
        {
            var theirs = item.Post.Trade;
            if (item.Post.Direction != opposite) continue;
            if (theirs?.Quantity is not { } quantity) { screen.NoQuantity++; continue; }
            if (UnitConversion.Ratio(theirs, mine, units) is not { } ratio) { screen.OtherUnit++; continue; }
            var time = Status(item.Conditions, "TIME");
            if (time == TradeConditions.NotMet) { screen.TimeMismatch++; continue; }
            var available = quantity * ratio;
            if (!buyer && mine.MinOrderQuantity is { } myMinimum && available < myMinimum) { screen.BelowMyMinimum++; continue; }
            var text = UnitConversion.Converted(theirs, mine, ratio)
                ? $"{Amount(quantity, item.Post.UnitName)} (= {Amount(available, subject.UnitName)})" : Amount(available, subject.UnitName);
            screen.Options.Add(new(item, available, buyer ? theirs.MinOrderQuantity * ratio : null,
                theirs.PriceBasis == "PER_UNIT" ? theirs.Price / ratio : null, time, Status(item.Conditions, "PRICE"), text, screen.Options.Count));
        }
        return screen;
    }

    private static SupplyPlanView? NotApplicable(string mode, string reason, MatchingSubject subject, IReadOnlyList<string>? notes = null) =>
        new(mode, "NOT_APPLICABLE", reason, subject.Trade?.Quantity, subject.UnitName, 0, 0, 0, [], null, null, null, notes ?? []);

    private static SupplyPlanView? ForBuyer(MatchingSubject subject, IEnumerable<SupplyCandidate> candidates,
        IReadOnlyDictionary<Guid, MatchingUnit> units, int maxCandidates)
    {
        if (subject.Trade?.Quantity is not { } need) return NotApplicable(Sourcing, "MISSING_QUANTITY", subject);
        if (subject.Trade.UnitId is null) return NotApplicable(Sourcing, "MISSING_UNIT", subject);
        var screen = Comparable(subject, candidates, units, maxCandidates, buyer: true);
        var notes = new List<string>();
        if (screen.Options.Count == 0) return NotApplicable(Sourcing, "NO_COMPARABLE_PARTNER", subject, ExclusionNotes(screen, notes, "nhà cung cấp"));
        var sufficient = screen.Options.Count(x => x.Available >= need && (x.MinOrder ?? 0) <= need);
        if (sufficient > 0)
            return new(Sourcing, "SINGLE_PARTNER", null, need, subject.UnitName, need, 100, sufficient, [], null, null, null, []);

        // Largest offers first needs the fewest suppliers; ties prefer a known delivery time, a lower price, relevance.
        var pool = screen.Options.OrderByDescending(x => x.Available)
            .ThenBy(x => x.TimeStatus == TradeConditions.Met ? 0 : 1)
            .ThenBy(x => x.UnitPrice.HasValue ? 0 : 1).ThenBy(x => x.UnitPrice ?? 0)
            .ThenBy(x => x.Candidate.Rank).ThenBy(x => x.Candidate.CompanyId.ToString("D"), StringComparer.Ordinal).ToList();
        var parts = new List<(Option Option, decimal Allocated)>();
        var remaining = need;
        while (remaining > 0 && pool.Count > 0)
        {
            // Last step: among suppliers that can finish alone, the one that forces the smallest purchase above the need.
            var finisher = pool.Where(x => x.Available >= remaining)
                .OrderBy(x => Math.Max(remaining, x.MinOrder ?? 0) - remaining).ThenBy(pool.IndexOf).FirstOrDefault();
            if (finisher is not null)
            {
                var allocated = Math.Max(remaining, finisher.MinOrder ?? 0);
                if (allocated > remaining)
                    notes.Add($"Mua dư {Amount(allocated - remaining, subject.UnitName)} để đạt đơn tối thiểu của {finisher.Candidate.DisplayName}.");
                parts.Add((finisher, allocated));
                remaining = 0;
                break;
            }
            // A middle step must reach the supplier's minimum order.
            var next = pool.FirstOrDefault(x => (x.MinOrder ?? 0) <= Math.Min(x.Available, remaining));
            if (next is null) break;
            parts.Add((next, next.Available));
            remaining -= next.Available;
            pool.Remove(next);
        }

        var covered = need - remaining;
        var allocatedTotal = parts.Sum(x => x.Allocated);
        var status = remaining <= 0 ? "COMBINED" : "PARTIAL";
        var lots = 0;
        var planParts = parts.Select(x =>
        {
            var trade = x.Option.Candidate.Post.Trade!;
            decimal? amount = trade.Price is not { } price ? null
                : trade.PriceBasis == "PER_UNIT" ? x.Option.UnitPrice * x.Allocated
                : x.Allocated == x.Option.Available ? price : null;
            if (trade.Price.HasValue && trade.PriceBasis == "TOTAL" && amount is null)
            {
                lots++;
                notes.Add($"{x.Option.Candidate.DisplayName} báo giá trọn lô; giá cho một phần lô cần thỏa thuận.");
            }
            return Part(x.Option, x.Allocated, need, amount);
        }).ToArray();
        var estimated = planParts.All(x => x.PartAmount.HasValue) ? planParts.Sum(x => x.PartAmount!.Value) : (decimal?)null;
        // A partial plan is compared with the budget of the part it covers: a unit budget scales exactly; a lot budget
        // cannot be split, so it only shows when the covered part alone already exceeds it.
        var perUnitBudget = subject.Trade.PriceBasis == "PER_UNIT";
        decimal? budget = subject.Trade.Price is not { } budgetPrice ? null
            : perUnitBudget ? budgetPrice * (status == "PARTIAL" ? covered : need) : budgetPrice;
        string amountStatus;
        if (estimated is null || budget is null) amountStatus = TradeConditions.Unknown;
        else if (estimated > budget) amountStatus = TradeConditions.NotMet;
        else amountStatus = status == "PARTIAL" && !perUnitBudget ? TradeConditions.Unknown : TradeConditions.Met;
        if (amountStatus == TradeConditions.NotMet)
            notes.Add($"Tổng chi phí ước tính vượt ngân sách {Percent(estimated!.Value - budget!.Value, budget.Value)}%.");
        var unpriced = planParts.Count(x => x.PartAmount is null) - lots;
        if (estimated is null && unpriced > 0)
            notes.Add($"Chưa ước tính được tổng chi phí vì {unpriced} nhà cung cấp chưa có đơn giá.");
        ExclusionNotes(screen, notes, "nhà cung cấp");
        CommonNotes(planParts, notes);
        if (status == "PARTIAL")
        {
            notes.Add($"Mới gom được {Amount(covered, subject.UnitName)} / {Amount(need, subject.UnitName)} ({Percent(covered, need)}%).");
            if (estimated.HasValue && budget.HasValue && perUnitBudget)
                notes.Add($"Chi phí và ngân sách tính cho {Amount(covered, subject.UnitName)} đã gom.");
            else if (estimated.HasValue && amountStatus == TradeConditions.Unknown && budget.HasValue)
                notes.Add($"Ngân sách là giá tổng cho {Amount(need, subject.UnitName)} nên chưa so được với phần đã gom.");
        }
        notes.Add("Số lượng do doanh nghiệp tự khai; xác nhận lại khi trao đổi.");
        if (estimated.HasValue) notes.Add("Chi phí chưa gồm vận chuyển và VAT nếu bài đăng không ghi.");
        return new(Sourcing, status, null, need, subject.UnitName, allocatedTotal, Math.Min(Percent(covered, need), 100), 0,
            planParts, estimated, budget, amountStatus, notes);
    }

    private static SupplyPlanView? ForSeller(MatchingSubject subject, IEnumerable<SupplyCandidate> candidates,
        IReadOnlyDictionary<Guid, MatchingUnit> units, int maxCandidates)
    {
        if (subject.Trade?.Quantity is not { } stock) return NotApplicable(Distribution, "MISSING_QUANTITY", subject);
        if (subject.Trade.UnitId is null) return NotApplicable(Distribution, "MISSING_UNIT", subject);
        if (subject.Trade.Price.HasValue && subject.Trade.PriceBasis == "TOTAL")
            return NotApplicable(Distribution, "LOT_PRICE", subject, ["Bạn báo giá trọn lô nên hệ thống không chia lô cho nhiều người mua."]);
        var screen = Comparable(subject, candidates, units, maxCandidates, buyer: false);
        var notes = new List<string>();
        if (screen.Options.Count == 0) return NotApplicable(Distribution, "NO_COMPARABLE_PARTNER", subject, ExclusionNotes(screen, notes, "bên mua"));
        var sufficient = screen.Options.Count(x => x.Available >= stock);
        if (sufficient > 0)
            return new(Distribution, "SINGLE_PARTNER", null, stock, subject.UnitName, stock, 100, sufficient, [], null, null, null, []);

        var minimum = subject.Trade.MinOrderQuantity;
        var remaining = stock;
        var parts = new List<(Option Option, decimal Allocated)>();
        foreach (var buyer in screen.Options.OrderBy(x => PriceRank(x.PriceStatus)).ThenByDescending(x => x.Available)
            .ThenBy(x => x.Candidate.Rank).ThenBy(x => x.Candidate.CompanyId.ToString("D"), StringComparer.Ordinal))
        {
            if (remaining <= 0) break;
            var allocated = Math.Min(buyer.Available, remaining);
            if (minimum is { } floor && allocated < floor)
            {
                notes.Add($"Còn {Amount(remaining, subject.UnitName)} chưa phân bổ vì nhỏ hơn đơn tối thiểu của bạn.");
                break;
            }
            parts.Add((buyer, allocated));
            remaining -= allocated;
        }
        var sold = stock - remaining;
        var price = subject.Trade.PriceBasis == "PER_UNIT" ? subject.Trade.Price : null;
        var planParts = parts.Select(x => Part(x.Option, x.Allocated, stock, price * x.Allocated)).ToArray();
        var revenue = price.HasValue ? planParts.Sum(x => x.PartAmount ?? 0) : (decimal?)null;
        var status = remaining <= 0 ? "COMBINED" : "PARTIAL";
        var underBudget = planParts.Count(x => x.PriceStatus == TradeConditions.NotMet);
        if (underBudget > 0) notes.Add($"{underBudget} bên mua có ngân sách thấp hơn giá bạn chào.");
        ExclusionNotes(screen, notes, "bên mua");
        CommonNotes(planParts, notes);
        if (status == "PARTIAL")
            notes.Add($"Bán được {Amount(sold, subject.UnitName)} / {Amount(stock, subject.UnitName)} ({Percent(sold, stock)}%).");
        notes.Add("Số lượng do doanh nghiệp tự khai; xác nhận lại khi trao đổi.");
        if (revenue.HasValue) notes.Add("Doanh thu ước tính chưa gồm vận chuyển và VAT nếu bài đăng không ghi.");
        return new(Distribution, status, null, stock, subject.UnitName, sold, Math.Min(Percent(sold, stock), 100), 0,
            planParts, revenue, null, null, notes);
    }

    private static SupplyPlanPart Part(Option option, decimal allocated, decimal target, decimal? amount)
    {
        var item = option.Candidate;
        return new(item.CompanyId, item.DisplayName, item.Rank, item.Post.BusinessNeedId, item.Post.Title,
            item.Post.Trade?.Specification, item.Post.Trade?.Location, option.QuantityText, option.Available, allocated,
            Math.Min(Percent(allocated, target), 100), option.MinOrder, option.TimeStatus, option.PriceStatus, option.UnitPrice, amount);
    }

    private static List<string> ExclusionNotes(Screen screen, List<string> notes, string partner)
    {
        if (screen.OtherUnit > 0) notes.Add($"{screen.OtherUnit} {partner} dùng đơn vị khác chưa quy đổi được, chưa tính vào phương án.");
        if (screen.NoQuantity > 0) notes.Add($"{screen.NoQuantity} {partner} chưa ghi số lượng, chưa tính vào phương án.");
        if (screen.TimeMismatch > 0) notes.Add($"{screen.TimeMismatch} {partner} có thời gian không khớp, đã bỏ qua.");
        if (screen.BelowMyMinimum > 0) notes.Add($"{screen.BelowMyMinimum} {partner} cần ít hơn đơn tối thiểu của bạn, chưa tính vào phương án.");
        return notes;
    }

    private static void CommonNotes(IReadOnlyList<SupplyPlanPart> parts, List<string> notes)
    {
        var unknownTime = parts.Count(x => x.TimeStatus != TradeConditions.Met);
        if (unknownTime > 0) notes.Add($"{unknownTime} bên chưa rõ thời gian giao, cần xác nhận khi trao đổi.");
        if (parts.Select(x => x.Specification?.Trim().ToLowerInvariant()).Where(x => !string.IsNullOrEmpty(x)).Distinct().Count() > 1)
            notes.Add("Các phần có quy cách khác nhau, kiểm tra quy cách đồng nhất trước khi đặt.");
    }

    private static string Status(IReadOnlyList<TradeCondition> conditions, string code) =>
        conditions.FirstOrDefault(x => x.Code == code)?.Status ?? TradeConditions.Unknown;

    private static int PriceRank(string status) => status switch { TradeConditions.Met => 0, TradeConditions.Unknown => 1, _ => 2 };
}
