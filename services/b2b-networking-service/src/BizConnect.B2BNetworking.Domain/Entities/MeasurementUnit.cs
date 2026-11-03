
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class MeasurementUnit
{
    public Guid MeasurementUnitId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public long Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
