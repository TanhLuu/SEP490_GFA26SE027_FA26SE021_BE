using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

/// <summary>What SA may change on a benefit: its presentation. Code, counting, the enforcing service and the default
/// for packages that never configured it belong to the code that enforces the benefit and ship with it
/// (seed + migration), so they are never accepted from the API.</summary>
public sealed class BenefitDefinitionUpdateInput
{
    [Required, Range(0, long.MaxValue)] public long? Version { get; init; }
    [Required, StringLength(150)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    [Required, StringLength(80)] public string Unit { get; init; } = "";
    [Required, Range(0, 100000)] public int? DisplayOrder { get; init; }
}
/// <summary>SA catalog row with the impact of changing it: active packages whose current version restricts the
/// benefit (excluded or limited), the associations owning them, and recorded uses.</summary>
public sealed record AdminBenefitDefinition(string Code, string Name, string? Description, string Unit,
    BenefitMeasureKind MeasureKind, BenefitResetPeriod ResetPeriod, BenefitDefaultWhenUnset DefaultWhenUnset,
    string EnforcedBy, ActiveStatus Status, int DisplayOrder, long Version,
    int RestrictingPackages, int RestrictingAssociations, int RecordedUses);

public sealed record PackageBenefitInput(string BenefitCode, bool Included, long? LimitValue);
public sealed record BenefitConsumeInput(Guid TenantId, Guid CompanyId, string BenefitCode, long Quantity,
    string IdempotencyKey, string SourceService, string SourceReference, Guid? ConsumptionId = null);
public sealed record BenefitBaselineInput(Guid TenantId, Guid CompanyId, string BenefitCode,
    string SourceService, IReadOnlyList<string> SourceReferences);
public sealed record BenefitDecision(bool Allowed, long? Limit, long Used, long? Remaining,
    DateTimeOffset? PeriodEnd, string? Code = null, bool Duplicate = false, Guid? ConsumptionId = null);
public sealed record MembershipBenefitView(string Code, string Name, string? Description, string Unit,
    BenefitMeasureKind MeasureKind, BenefitResetPeriod ResetPeriod, bool Included, long? Limit,
    long Used, long? Remaining, DateTimeOffset? PeriodEnd);
public sealed record MembershipBenefitsView(Guid TenantId, Guid CompanyId, Guid MembershipId,
    Guid SubscriptionId, IReadOnlyList<MembershipBenefitView> Benefits);
public sealed record MembershipBenefitClock(TimeZoneInfo TimeZone);

public static class MembershipBenefitPeriods
{
    public static (DateTimeOffset Start, DateTimeOffset? End) Resolve(BenefitMeasureKind kind, BenefitResetPeriod reset,
        Membership member, MembershipPackageSubscription term, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (kind == BenefitMeasureKind.CONCURRENT || reset == BenefitResetPeriod.NONE)
            return (member.CreatedAt, null);
        if (reset == BenefitResetPeriod.TERM)
            return (term.StartsAt!.Value, term.EndsAt);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var start = new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return (new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(start, zone)),
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(start.AddMonths(1), zone)));
    }
}
