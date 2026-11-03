using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MeasurementUnitRules
{
    public static MeasurementUnit Create(string name, bool active, DateTimeOffset now)
    {
        var unit = new MeasurementUnit { MeasurementUnitId = Guid.NewGuid(), CreatedAt = now };
        unit.Code = "DVT-" + unit.MeasurementUnitId.ToString("N").ToUpperInvariant();
        unit.Set(name, active); unit.UpdatedAt = now; return unit;
    }
    public static void Update(this MeasurementUnit measurementUnit, string name, bool active, long version, DateTimeOffset now)
    {
        if (measurementUnit.Version != version) throw new BusinessNeedRuleViolation("MEASUREMENT_UNIT_VERSION_CONFLICT", true);
        measurementUnit.Set(name, active); measurementUnit.Version++; measurementUnit.UpdatedAt = now;
    }
    private static void Set(this MeasurementUnit measurementUnit, string name, bool active)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 100 || name.Any(char.IsControl))
            throw new BusinessNeedRuleViolation("INVALID_MEASUREMENT_UNIT");
        measurementUnit.Name = name; measurementUnit.IsActive = active;
    }
}
