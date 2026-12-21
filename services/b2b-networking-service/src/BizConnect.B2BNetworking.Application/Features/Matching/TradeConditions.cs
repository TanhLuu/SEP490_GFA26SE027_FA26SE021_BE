using BizConnect.B2BNetworking.Domain.Entities;
using static BizConnect.B2BNetworking.Application.Features.Matching.TradeFormat;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>One trade term of a recommendation compared with the related post: Code is PRICE, QUANTITY, MIN_ORDER, TIME, LOCATION or SPEC; Status is MET, NOT_MET or UNKNOWN; Detail explains it in Vietnamese.</summary>
/// <param name="Share">For a quantity NOT_MET, the share of the viewer's amount the partner covers (0..1); used for ordering (<see cref="TradeFit"/>).</param>
public sealed record TradeCondition(string Code, string Status, string Detail, double? Share = null);

/// <summary>
/// Compares the structured trade terms of a post with the opposite-direction post of a recommended partner, from the
/// point of view of the post's owner: a buyer asks whether the seller covers the need, a seller whether the buyer takes
/// the whole offer. Shown next to the content relevance, never merged into one "match percentage". Quantities and unit
/// prices are converted through packaging and standard units (<see cref="UnitConversion"/>); values that still cannot be
/// compared (missing data, a different pricing basis, units of another kind) are UNKNOWN, never NOT_MET. A lot price
/// (TOTAL) is never split into a unit price. Places are compared by province or city only (LOCATION). Measured
/// specifications of the two posts are compared by <see cref="Specifications"/> (SPEC), only when both state a measure
/// of the same kind.
/// </summary>
public static class TradeConditions
{
    public const string Met = "MET", NotMet = "NOT_MET", Unknown = "UNKNOWN";

    public static IReadOnlyList<TradeCondition> Evaluate(string subjectDirection, BusinessNeedTradeDetails? subject,
        string? subjectUnit, MatchingPost? post, IReadOnlyDictionary<Guid, MatchingUnit>? units = null, string? subjectTitle = null)
    {
        if (post is null || subjectDirection is not ("BUY" or "SELL")) return [];
        var catalog = units ?? UnitConversion.NoUnits;
        var view = new Sides(subjectDirection == "BUY", subject, subjectUnit, post.Trade, post.UnitName, catalog);
        var conditions = new List<TradeCondition> { Price(view), Quantity(view) };
        if (MinOrder(view) is { } minimum) conditions.Add(minimum);
        conditions.Add(Time(view));
        conditions.Add(Location(view));
        if (Specifications.Compare(subjectTitle, subject?.Specification, post.Title, post.Trade?.Specification) is { } specification)
            conditions.Add(specification);
        return conditions;
    }

    /// <summary>The viewer's post ("mine") and the partner's ("theirs"), with the buyer/seller roles they play.</summary>
    private sealed record Sides(bool Buying, BusinessNeedTradeDetails? Mine, string? MyUnit, BusinessNeedTradeDetails? Theirs,
        string? TheirUnit, IReadOnlyDictionary<Guid, MatchingUnit> Units)
    {
        public BusinessNeedTradeDetails? Buy => Buying ? Mine : Theirs;
        public BusinessNeedTradeDetails? Sell => Buying ? Theirs : Mine;
        public string? BuyUnit => Buying ? MyUnit : TheirUnit;
        /// <summary>How many of my units one of the partner's units equals.</summary>
        public decimal? Ratio => UnitConversion.Ratio(Theirs, Mine, Units);
        /// <summary>Why amounts in the two units cannot be compared, naming both units when known.</summary>
        public string UnitMismatch => string.IsNullOrWhiteSpace(MyUnit) || string.IsNullOrWhiteSpace(TheirUnit)
            ? "Hai bên dùng đơn vị khác nhau, chưa quy đổi được."
            : $"Bài của bạn tính theo {MyUnit}, bài của đối tác theo {TheirUnit}; hai đơn vị không quy đổi được.";
        /// <summary>The partner's amount in my unit, with the original amount when it was converted.</summary>
        public string TheirAmount(decimal amount, decimal ratio) => UnitConversion.Converted(Theirs!, Mine!, ratio)
            ? $"{Amount(amount, TheirUnit)} (= {Amount(amount * ratio, MyUnit)})" : Amount(amount * ratio, MyUnit);
    }

    private static TradeCondition Price(Sides view)
    {
        var (buy, sell) = (view.Buy, view.Sell);
        if (buy?.Price is not { } budget || sell?.Price is not { } offer)
            return new("PRICE", Unknown, Missing(view.Mine?.Price is null, view.Theirs?.Price is null, "giá"));
        // One seller unit equals this many buyer units.
        var sellToBuy = UnitConversion.Ratio(sell, buy, view.Units);
        if (buy.PriceBasis == "TOTAL" && sell.PriceBasis == "PER_UNIT")
        {
            if (buy.Quantity is not { } amount || sellToBuy is not { } ratio)
                return new("PRICE", Unknown, "Cần số lượng mua và đơn vị quy đổi được để tính tổng từ đơn giá bán.");
            var total = offer / ratio * amount;
            return total <= budget
                ? new("PRICE", Met, $"Chi phí theo đơn giá bán cho {Amount(amount, view.BuyUnit)}: {Money(total)}; ngân sách tổng {Money(budget)}.")
                : new("PRICE", NotMet, $"Chi phí theo đơn giá bán cho {Amount(amount, view.BuyUnit)}: {Money(total)}; ngân sách tổng {Money(budget)} (vượt {Percent(total - budget, budget)}%).");
        }
        if (buy.PriceBasis != sell.PriceBasis)
            return new("PRICE", Unknown, "Hai bên tính giá khác nhau (giá tổng và giá theo đơn vị).");
        if (buy.PriceBasis == "PER_UNIT")
        {
            if (view.Ratio is not { } ratio)
                return new("PRICE", Unknown, view.UnitMismatch);
            // Both unit prices in the viewer's unit; the partner's original price is kept when it was converted.
            var theirs = view.Theirs!.Price!.Value / ratio;
            var (myOffer, myBudget) = view.Buying ? (theirs, budget) : (offer, theirs);
            var per = string.IsNullOrWhiteSpace(view.MyUnit) ? "" : "/" + view.MyUnit;
            var original = UnitConversion.Converted(view.Theirs, view.Mine!, ratio) && !string.IsNullOrWhiteSpace(view.TheirUnit)
                ? $" (giá gốc {Money(view.Theirs.Price.Value)}/{view.TheirUnit})" : "";
            var offerText = view.Buying ? $"Giá chào {Money(myOffer)}{per}{original}" : $"Giá chào {Money(myOffer)}{per}";
            var budgetText = view.Buying ? $"ngân sách {Money(myBudget)}{per}" : $"ngân sách {Money(myBudget)}{per}{original}";
            return myOffer <= myBudget
                ? new("PRICE", Met, $"{offerText} nằm trong {budgetText}.")
                : new("PRICE", NotMet, $"{offerText} vượt {budgetText} (vượt {Percent(myOffer - myBudget, myBudget)}%).");
        }
        // Two lot prices are only comparable for the same quantity once converted.
        if (buy.Quantity is not { } wanted || sell.Quantity is not { } offered || sellToBuy is not { } lotRatio || offered * lotRatio != wanted)
            return new("PRICE", Unknown, "Chưa xác nhận hai giá tổng áp dụng cho cùng số lượng và đơn vị.");
        return offer <= budget
            ? new("PRICE", Met, $"Giá chào {Money(offer)} nằm trong ngân sách {Money(budget)}.")
            : new("PRICE", NotMet, $"Giá chào {Money(offer)} vượt ngân sách {Money(budget)} (vượt {Percent(offer - budget, budget)}%).");
    }

    private static TradeCondition Quantity(Sides view)
    {
        if (view.Mine?.Quantity is not { } mine || view.Theirs?.Quantity is not { } theirs)
            return new("QUANTITY", Unknown, Missing(view.Mine?.Quantity is null, view.Theirs?.Quantity is null, "số lượng"));
        if (view.Ratio is not { } ratio)
            return new("QUANTITY", Unknown, view.UnitMismatch);
        var converted = theirs * ratio;
        var their = view.TheirAmount(theirs, ratio);
        var share = mine > 0 ? (double)Math.Min(1m, converted / mine) : 0;
        if (view.Buying)
            return converted >= mine
                ? new("QUANTITY", Met, $"Bên bán có {their}, đáp ứng nhu cầu {Amount(mine, view.MyUnit)}.")
                : new("QUANTITY", NotMet, $"Bên bán có {their}, đáp ứng {Percent(converted, mine)}% nhu cầu {Amount(mine, view.MyUnit)}.", share);
        return converted >= mine
            ? new("QUANTITY", Met, $"Bên mua cần {their}, đủ để mua hết {Amount(mine, view.MyUnit)} của bạn.")
            : new("QUANTITY", NotMet, $"Bên mua cần {their}; bạn bán được {Percent(converted, mine)}%, còn dư {Amount(mine - converted, view.MyUnit)}.", share);
    }

    /// <summary>Only when the selling post states a minimum order; no UNKNOWN noise otherwise.</summary>
    private static TradeCondition? MinOrder(Sides view)
    {
        if (view.Sell?.MinOrderQuantity is not { } minimum) return null;
        if (view.Buy?.Quantity is null)
            return new("MIN_ORDER", Unknown, view.Buying ? "Bài của bạn chưa ghi số lượng để so với đơn tối thiểu của bên bán."
                : "Bài của đối tác chưa ghi số lượng để so với đơn tối thiểu của bạn.");
        if (view.Ratio is not { } ratio)
            return new("MIN_ORDER", Unknown, view.UnitMismatch);
        // Both values in the viewer's unit.
        var moq = view.Buying ? minimum * ratio : minimum;
        var wanted = view.Buying ? view.Mine!.Quantity!.Value : view.Theirs!.Quantity!.Value * ratio;
        var (moqText, wantedText) = (Amount(moq, view.MyUnit), Amount(wanted, view.MyUnit));
        if (view.Buying)
            return wanted >= moq
                ? new("MIN_ORDER", Met, $"Bên bán nhận đơn từ {moqText}; bạn cần {wantedText}.")
                : new("MIN_ORDER", NotMet, $"Bên bán chỉ nhận đơn từ {moqText}; bạn cần {wantedText}.");
        return wanted >= moq
            ? new("MIN_ORDER", Met, $"Bên mua cần {wantedText}, đạt đơn tối thiểu {moqText} của bạn.")
            : new("MIN_ORDER", NotMet, $"Bên mua cần {wantedText}, thấp hơn đơn tối thiểu {moqText} của bạn.");
    }

    private static TradeCondition Time(Sides view)
    {
        static bool Undated(BusinessNeedTradeDetails? side) => side is null || side.RequiredFrom is null && side.RequiredUntil is null;
        var (buy, sell) = (view.Buy, view.Sell);
        if (buy is null || sell is null || Undated(buy) || Undated(sell))
            return new("TIME", Unknown, Missing(Undated(view.Mine), Undated(view.Theirs), "thời gian"));
        // An open end of a window is unbounded on that side.
        var overlap = (buy.RequiredFrom ?? DateTimeOffset.MinValue) <= (sell.RequiredUntil ?? DateTimeOffset.MaxValue)
                      && (sell.RequiredFrom ?? DateTimeOffset.MinValue) <= (buy.RequiredUntil ?? DateTimeOffset.MaxValue);
        return overlap
            ? new("TIME", Met, "Khoảng thời gian của hai bên có giao nhau.")
            : new("TIME", NotMet, "Khoảng thời gian của hai bên không giao nhau.");
    }

    /// <summary>
    /// Same province or city: the last part of "Quận 7, TP. Hồ Chí Minh". Districts are not compared, since delivery
    /// within one city is the norm for the association's members.
    /// </summary>
    private static TradeCondition Location(Sides view)
    {
        var (mine, theirs) = (Province(view.Mine?.Location), Province(view.Theirs?.Location));
        if (mine is null || theirs is null)
            return new("LOCATION", Unknown, Missing(mine is null, theirs is null, "khu vực"));
        return mine.Value.Key == theirs.Value.Key
            ? new("LOCATION", Met, $"Hai bên cùng ở {theirs.Value.Name}.")
            : new("LOCATION", NotMet, $"Bài của bạn ở {mine.Value.Name}, bài của đối tác ở {theirs.Value.Name}.");
    }

    private static (string Key, string Name)? Province(string? location)
    {
        var name = location?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        if (string.IsNullOrWhiteSpace(name)) return null;
        var key = string.Join(' ', ProductTitles.Words(name).Where(x => x is not ("tp" or "thanh" or "pho" or "tinh")));
        if (key is "hcm" or "sai gon") key = "ho chi minh";
        return key.Length == 0 ? null : (key, name);
    }

    /// <summary>Says whose post lacks the value, so the owner knows whether to complete their own post.</summary>
    private static string Missing(bool mine, bool theirs, string term) => (mine, theirs) switch
    {
        (true, true) => $"Cả bài của bạn và bài của đối tác đều chưa ghi {term}.",
        (true, false) => $"Bài của bạn chưa ghi {term}; bổ sung để so với bài của đối tác.",
        _ => $"Bài của đối tác chưa ghi {term}."
    };
}
