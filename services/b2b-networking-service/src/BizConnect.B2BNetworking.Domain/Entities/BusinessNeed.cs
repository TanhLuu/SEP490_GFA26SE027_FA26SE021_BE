using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class BusinessNeed
{
    public Guid? ProductCategoryId { get; set; }
    public ProductCategory? ProductCategory { get; set; }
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
    /// <summary>Short product specification shown beside partner posts; never compared automatically.</summary>
    public string? Specification { get; set; }
    /// <summary>Smallest order a SELL post accepts, in <see cref="UnitId"/>.</summary>
    public decimal? MinOrderQuantity { get; set; }
    /// <summary>Packaging: one <see cref="UnitId"/> contains <see cref="PackContentQuantity"/> of <see cref="PackContentUnitId"/>.</summary>
    public decimal? PackContentQuantity { get; set; }
    public Guid? PackContentUnitId { get; set; }
    public MeasurementUnit? PackContentUnit { get; set; }
    public List<BusinessNeedScope> Scopes { get; set; } = [];
}
