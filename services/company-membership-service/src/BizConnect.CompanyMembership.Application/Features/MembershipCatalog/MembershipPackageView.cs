using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;

/// <summary>API shape of <see cref="MembershipPackage"/>: the fields the entity serialized, plus
/// <see cref="EffectiveAiQuestionsPerMonth"/>: the questions a member really gets, because the association's platform
/// plan caps every package (null while that ceiling cannot be read).</summary>
public sealed record MembershipPackageView(Guid PackageId, Guid TenantId, string Code, string Name, string? Description, decimal? Price, string? BillingCycle, int CurrentVersion, Guid? CurrentVersionId, long? AiQuestionsPerMonth, long? ConnectionRequestsPerMonth, long? MeetingRequestsPerMonth, long? MaxOpenBusinessNeeds, PackagePromotionOffer? Promotion, ActiveStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long? EffectiveAiQuestionsPerMonth = null)
{
    public static MembershipPackageView From(MembershipPackage x) => From(x, null);

    public static MembershipPackageView From(MembershipPackage x, long? questionCeiling) => new(x.PackageId, x.TenantId, x.Code, x.Name, x.Description, x.Price, x.BillingCycle, x.CurrentVersion, x.CurrentVersionId, x.AiQuestionsPerMonth, x.ConnectionRequestsPerMonth, x.MeetingRequestsPerMonth, x.MaxOpenBusinessNeeds, x.Promotion, x.Status, x.CreatedAt, x.UpdatedAt,
        // Same rule as the allowance check (MembershipAllowanceActions): an empty package value means the ceiling.
        questionCeiling is { } ceiling ? Math.Min(x.AiQuestionsPerMonth ?? ceiling, ceiling) : null);

    /// <summary>The platform plan's monthly question ceiling, or null when Platform Tenant cannot be reached: the
    /// catalog still opens, showing only the package value.</summary>
    public static async Task<long?> QuestionCeilingAsync(IPlatformMembershipQuota? quota, Guid tenant, CancellationToken ct)
    {
        if (quota is null)
            return null;
        try
        {
            return await quota.AiQuestionsAsync(tenant, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }
}
