using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Converts the quantity of one post into the unit of another. A post's unit is first unpacked with its own packaging
/// ("1 thùng = 50 cái"), then mapped to its base unit with the catalog's standard conversion ("1 tấn = 1000 kg").
/// Two posts are comparable when they share a unit or reach the same base this way. Nothing is guessed: units of
/// different kinds (kg and lít), or packaging no post declared, stay incomparable.
/// </summary>
public static class UnitConversion
{
    public static readonly IReadOnlyDictionary<Guid, MatchingUnit> NoUnits = new Dictionary<Guid, MatchingUnit>();

    /// <summary>How many base units one unit of the post equals, and that base unit.</summary>
    public static (decimal Factor, Guid Unit)? Normalized(BusinessNeedTradeDetails? trade, IReadOnlyDictionary<Guid, MatchingUnit> units)
    {
        if (trade?.UnitId is not { } unit) return null;
        var factor = 1m;
        var current = unit;
        if (trade.PackContentQuantity is { } content && trade.PackContentUnitId is { } contentUnit)
        {
            factor *= content;
            current = contentUnit;
        }
        if (units.TryGetValue(current, out var info) && info.BaseUnitId is { } baseUnit && info.FactorToBase is { } toBase)
        {
            factor *= toBase;
            current = baseUnit;
        }
        return (factor, current);
    }

    /// <summary>
    /// How many units of <paramref name="to"/>'s post one unit of <paramref name="from"/>'s post equals, or null when the
    /// two cannot be compared. The same unit is 1 even when only one side declared packaging for it.
    /// </summary>
    public static decimal? Ratio(BusinessNeedTradeDetails? from, BusinessNeedTradeDetails? to, IReadOnlyDictionary<Guid, MatchingUnit> units)
    {
        if (from?.UnitId is null || to?.UnitId is null) return null;
        if (Normalized(from, units) is { } a && Normalized(to, units) is { } b && a.Unit == b.Unit && b.Factor != 0)
            return a.Factor / b.Factor;
        return from.UnitId == to.UnitId ? 1m : null;
    }

    /// <summary>True when the ratio changes the number or the unit, so the original value should be shown too.</summary>
    public static bool Converted(BusinessNeedTradeDetails from, BusinessNeedTradeDetails to, decimal ratio) =>
        ratio != 1m || from.UnitId != to.UnitId;
}
