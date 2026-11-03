using System.Globalization;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>One trade term of a recommendation compared with the related post: Code is PRICE, QUANTITY or TIME; Status is MET, NOT_MET or UNKNOWN; Detail explains it in Vietnamese.</summary>
public sealed record TradeCondition(string Code, string Status, string Detail);

/// <summary>
/// Compares the structured trade terms of a post with the opposite-direction post of a recommended partner. Shown
/// next to the content relevance, never merged into one "match percentage". Only comparable values are compared:
/// missing data, a different pricing basis or a different unit is UNKNOWN, never NOT_MET. Places are not compared.
/// </summary>
public static class TradeConditions
{
    public const string Met = "MET", NotMet = "NOT_MET", Unknown = "UNKNOWN";
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static IReadOnlyList<TradeCondition> Evaluate(string subjectDirection, BusinessNeedTradeDetails? subject,
        string? subjectUnit, MatchingPost? post)
    {
        if (post is null || subjectDirection is not ("BUY" or "SELL")) return [];
        var buying = subjectDirection == "BUY";
        var buy = buying ? subject : post.Trade;
        var sell = buying ? post.Trade : subject;
        var buyUnit = buying ? subjectUnit : post.UnitName;
        return [Price(buy, sell, buyUnit), Quantity(buy, sell, buyUnit), Time(buy, sell)];
    }

    private static bool SameUnit(BusinessNeedTradeDetails buy, BusinessNeedTradeDetails sell) =>
        buy.UnitId is { } unit && unit == sell.UnitId;

    private static TradeCondition Price(BusinessNeedTradeDetails? buy, BusinessNeedTradeDetails? sell, string? unit)
    {
        if (buy?.Price is not { } budget || sell?.Price is not { } offer)
            return new("PRICE", Unknown, "Chưa đủ thông tin giá của hai bên để so sánh.");
        if (buy.PriceBasis == "TOTAL" && sell.PriceBasis == "PER_UNIT")
        {
            if (buy.Quantity is not { } amount || !SameUnit(buy, sell))
                return new("PRICE", Unknown, "Cần số lượng mua và cùng đơn vị để tính tổng từ đơn giá bán.");
            var total = offer * amount;
            return new("PRICE", total <= budget ? Met : NotMet,
                $"Chi phí theo đơn giá bán cho {Number(amount)} {unit}: {Money(total)}; ngân sách tổng {Money(budget)}.");
        }
        if (buy.PriceBasis != sell.PriceBasis)
            return new("PRICE", Unknown, "Hai bên tính giá khác nhau (giá tổng và giá theo đơn vị).");
        if (buy.PriceBasis == "PER_UNIT" && !SameUnit(buy, sell))
            return new("PRICE", Unknown, "Hai bên dùng đơn vị tính giá khác nhau.");
        // A total price is only comparable for the same quantity in the same unit.
        if (buy.PriceBasis == "TOTAL" && (buy.Quantity is null || sell.Quantity is null || buy.Quantity != sell.Quantity || !SameUnit(buy, sell)))
            return new("PRICE", Unknown, "Chưa xác nhận hai giá tổng áp dụng cho cùng số lượng và đơn vị.");
        var per = buy.PriceBasis == "PER_UNIT" && !string.IsNullOrWhiteSpace(unit) ? "/" + unit : "";
        return offer <= budget
            ? new("PRICE", Met, $"Giá chào {Money(offer)}{per} nằm trong ngân sách {Money(budget)}{per}.")
            : new("PRICE", NotMet, $"Giá chào {Money(offer)}{per} vượt ngân sách {Money(budget)}{per}.");
    }

    private static TradeCondition Quantity(BusinessNeedTradeDetails? buy, BusinessNeedTradeDetails? sell, string? unit)
    {
        if (buy?.Quantity is not { } wanted || sell?.Quantity is not { } offered)
            return new("QUANTITY", Unknown, "Chưa đủ thông tin số lượng của hai bên để so sánh.");
        if (!SameUnit(buy, sell))
            return new("QUANTITY", Unknown, "Hai bên dùng đơn vị tính số lượng khác nhau.");
        var name = string.IsNullOrWhiteSpace(unit) ? "" : " " + unit;
        return offered >= wanted
            ? new("QUANTITY", Met, $"Bên bán có {Number(offered)}{name}, đáp ứng nhu cầu {Number(wanted)}{name}.")
            : new("QUANTITY", NotMet, $"Bên bán có {Number(offered)}{name}, ít hơn nhu cầu {Number(wanted)}{name}.");
    }

    private static TradeCondition Time(BusinessNeedTradeDetails? buy, BusinessNeedTradeDetails? sell)
    {
        if (buy is null || sell is null || buy.RequiredFrom is null && buy.RequiredUntil is null ||
            sell.RequiredFrom is null && sell.RequiredUntil is null)
            return new("TIME", Unknown, "Chưa đủ thông tin thời gian của hai bên.");
        // An open end of a window is unbounded on that side.
        var overlap = (buy.RequiredFrom ?? DateTimeOffset.MinValue) <= (sell.RequiredUntil ?? DateTimeOffset.MaxValue)
                      && (sell.RequiredFrom ?? DateTimeOffset.MinValue) <= (buy.RequiredUntil ?? DateTimeOffset.MaxValue);
        return overlap
            ? new("TIME", Met, "Khoảng thời gian của hai bên có giao nhau.")
            : new("TIME", NotMet, "Khoảng thời gian của hai bên không giao nhau.");
    }

    private static string Money(decimal value) => value.ToString("#,##0.##", Vietnamese) + " đ";
    private static string Number(decimal value) => value.ToString("#,##0.###", Vietnamese);
}
