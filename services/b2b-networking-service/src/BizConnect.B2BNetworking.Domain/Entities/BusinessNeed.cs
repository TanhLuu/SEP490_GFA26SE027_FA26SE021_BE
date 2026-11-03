using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class BusinessNeed
{
    public Guid BusinessNeedId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public NeedType NeedType { get; set; }
    public BusinessNeedStatus Status { get; set; } = BusinessNeedStatus.DRAFT;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
    public string PriceBasis { get; set; } = "TOTAL";
    public decimal? Price { get; set; }
    public decimal? Quantity { get; set; }
    public Guid? UnitId { get; set; }
    public MeasurementUnit? Unit { get; set; }
    public string? Location { get; set; }
    public DateTimeOffset? RequiredFrom { get; set; }
    public DateTimeOffset? RequiredUntil { get; set; }
    public List<BusinessNeedScope> Scopes { get; set; } = [];
}
