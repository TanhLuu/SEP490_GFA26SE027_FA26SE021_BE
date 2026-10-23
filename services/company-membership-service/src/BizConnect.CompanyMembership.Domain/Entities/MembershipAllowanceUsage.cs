namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipAllowanceUsage
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid SubscriptionId { get; set; }
    public string BenefitCode { get; set; } = "";
    public DateTimeOffset PeriodStart { get; set; }
    public DateTimeOffset? PeriodEnd { get; set; }
    public long Quantity { get; set; }
    public long RequestedQuantity { get; set; }
    public string SourceService { get; set; } = "";
    public string SourceReference { get; set; } = "";
    public string OperationKey { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public Guid? ReleasesUsageId { get; set; }
    public bool IsReleaseTombstone { get; set; }
    public bool Allowed { get; set; }
    public string? DenialCode { get; set; }
    public long? LimitSnapshot { get; set; }
    public long UsedSnapshot { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
