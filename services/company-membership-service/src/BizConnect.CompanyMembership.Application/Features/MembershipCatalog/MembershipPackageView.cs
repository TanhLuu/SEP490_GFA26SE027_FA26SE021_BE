using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;

/// <summary>API shape of <see cref="MembershipPackage"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record MembershipPackageView(Guid PackageId, Guid TenantId, string Code, string Name, string? Description, decimal? Price, string? BillingCycle, int CurrentVersion, Guid? CurrentVersionId, long? AiQuestionsPerMonth, long? ConnectionRequestsPerMonth, long? MeetingRequestsPerMonth, long? MaxOpenBusinessNeeds, PackagePromotionOffer? Promotion, ActiveStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static MembershipPackageView From(MembershipPackage x) => new(x.PackageId, x.TenantId, x.Code, x.Name, x.Description, x.Price, x.BillingCycle, x.CurrentVersion, x.CurrentVersionId, x.AiQuestionsPerMonth, x.ConnectionRequestsPerMonth, x.MeetingRequestsPerMonth, x.MaxOpenBusinessNeeds, x.Promotion, x.Status, x.CreatedAt, x.UpdatedAt);
}
