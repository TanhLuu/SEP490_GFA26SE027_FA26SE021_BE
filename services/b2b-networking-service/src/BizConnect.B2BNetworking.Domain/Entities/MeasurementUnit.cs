
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class MeasurementUnit
{
    public Guid MeasurementUnitId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Standard conversion: one unit equals <see cref="FactorToBase"/> of the base unit (a single level).</summary>
    public Guid? BaseUnitId { get; set; }
    public MeasurementUnit? BaseUnit { get; set; }
    public decimal? FactorToBase { get; set; }
    public long Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
