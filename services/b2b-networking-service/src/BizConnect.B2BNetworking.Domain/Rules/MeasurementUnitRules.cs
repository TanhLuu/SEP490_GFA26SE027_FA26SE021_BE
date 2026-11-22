using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MeasurementUnitRules
{
    /// <summary>Largest standard conversion factor accepted (1 km² = 1,000,000 m² fits comfortably).</summary>
    public const decimal MaxFactor = 1_000_000_000_000m;

    public static MeasurementUnit Create(string name, bool active, DateTimeOffset now, Guid? baseUnitId = null, decimal? factorToBase = null)
    {
        var unit = new MeasurementUnit { MeasurementUnitId = Guid.NewGuid(), CreatedAt = now };
        unit.Code = "DVT-" + unit.MeasurementUnitId.ToString("N").ToUpperInvariant();
        unit.Set(name, active); unit.SetConversion(baseUnitId, factorToBase); unit.UpdatedAt = now; return unit;
    }
    public static void Update(this MeasurementUnit measurementUnit, string name, bool active, long version, DateTimeOffset now,
        Guid? baseUnitId = null, decimal? factorToBase = null)
    {
        if (measurementUnit.Version != version) throw new BusinessNeedRuleViolation("MEASUREMENT_UNIT_VERSION_CONFLICT", true);
        measurementUnit.Set(name, active); measurementUnit.SetConversion(baseUnitId, factorToBase);
        measurementUnit.Version++; measurementUnit.UpdatedAt = now;
    }
    /// <summary>
    /// A standard conversion names the base unit and how many base units one unit equals. Both are set or neither;
    /// a unit is never its own base. Whether the base exists and has no base itself is checked against the catalog.
    /// </summary>
    private static void SetConversion(this MeasurementUnit measurementUnit, Guid? baseUnitId, decimal? factorToBase)
    {
        if (baseUnitId.HasValue != factorToBase.HasValue || baseUnitId == Guid.Empty || baseUnitId == measurementUnit.MeasurementUnitId ||
            factorToBase is { } factor && (factor <= 0 || factor > MaxFactor || decimal.Round(factor, 10) != factor))
            throw new BusinessNeedRuleViolation("INVALID_MEASUREMENT_UNIT_CONVERSION");
        measurementUnit.BaseUnitId = baseUnitId; measurementUnit.FactorToBase = factorToBase;
    }
    private static void Set(this MeasurementUnit measurementUnit, string name, bool active)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 100 || name.Any(char.IsControl))
            throw new BusinessNeedRuleViolation("INVALID_MEASUREMENT_UNIT");
        measurementUnit.Name = name; measurementUnit.IsActive = active;
    }
}
