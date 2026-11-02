using MediatR;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.PublicLanding;
/// <summary>Purchased package limits. Null AI inherits the SaaS ceiling; other null limits are unlimited.</summary>
public sealed record PublicPackageLimit(string FieldName, string Name, string Unit, long? Limit, string PeriodLabel);
public sealed record PublicPackage(Guid PackageId, string Name, string? Description, decimal? Price, string? BillingCycle, IReadOnlyList<PublicPackageLimit> Limits, PackagePromotionOffer? Promotion = null);
/// <summary>Only companies that chose a PUBLIC profile; nothing else about them.</summary>
public sealed record PublicMember(Guid CompanyId, string DisplayName);
public sealed record PublicLandingView(Guid TenantId, IReadOnlyList<PublicPackage> Packages, int ActiveMemberCount, IReadOnlyList<PublicMember> FeaturedMembers);
/// <summary>Anonymous association portal data owned by Company: packages on sale, the active member count and consenting members.</summary>
public interface IPublicLandingStore
{
    Task<List<MembershipPackage>> PackagesAsync(Guid tenant, CancellationToken ct);
    Task<Dictionary<Guid, MembershipPackageVersion>> VersionsAsync(Guid[] ids, CancellationToken ct);
    Task<IReadOnlyList<PublicMember>> FeaturedAsync(Guid tenant, int limit, CancellationToken ct);
    Task<int> ActiveCountAsync(Guid tenant, CancellationToken ct);
}
