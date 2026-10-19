namespace BizConnect.B2BNetworking.Domain;

public sealed class MeasurementUnit
{
    public Guid MeasurementUnitId { get; private set; }
    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public bool IsActive { get; private set; } = true;
    public long Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public static MeasurementUnit Create(string name, bool active, DateTimeOffset now)
    {
        var unit = new MeasurementUnit { MeasurementUnitId = Guid.NewGuid(), CreatedAt = now };
        unit.Code = "DVT-" + unit.MeasurementUnitId.ToString("N").ToUpperInvariant();
        unit.Set(name, active); unit.UpdatedAt = now; return unit;
    }
    public void Update(string name, bool active, long version, DateTimeOffset now)
    {
        if (Version != version) throw new BusinessNeedRuleViolation("MEASUREMENT_UNIT_VERSION_CONFLICT", true);
        Set(name, active); Version++; UpdatedAt = now;
    }
    private void Set(string name, bool active)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 100 || name.Any(char.IsControl))
            throw new BusinessNeedRuleViolation("INVALID_MEASUREMENT_UNIT");
        Name = name; IsActive = active;
    }
}
