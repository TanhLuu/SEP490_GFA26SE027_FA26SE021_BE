using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public enum BenefitMeasureKind { COUNTER, CONCURRENT }
public enum BenefitResetPeriod { NONE, MONTH, TERM }
public enum BenefitDefaultWhenUnset { UNLIMITED, NOT_INCLUDED }

public sealed class MembershipBenefitDefinition : IVersionedEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Unit { get; set; } = "";
    public BenefitMeasureKind MeasureKind { get; set; }
    public BenefitResetPeriod ResetPeriod { get; set; }
    public BenefitDefaultWhenUnset DefaultWhenUnset { get; set; }
    public string EnforcedBy { get; set; } = "";
    public ActiveStatus Status { get; set; }
    public int DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}

// Billing periods keep their purchased limits and counting semantics.
public sealed class MembershipPackageVersionBenefit
{
    public Guid PackageVersionId { get; set; }
    public string BenefitCode { get; set; } = "";
    public long? LimitValue { get; set; }
    public bool Included { get; set; }
    public BenefitMeasureKind MeasureKind { get; set; }
    public BenefitResetPeriod ResetPeriod { get; set; }
}

public sealed class MembershipBenefitUsage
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
    public long? RemainingSnapshot { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
