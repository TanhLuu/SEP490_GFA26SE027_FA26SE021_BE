using MediatR;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.PublicLanding;

/// <summary>Purchased package limits. Null AI inherits the SaaS ceiling; other null limits are unlimited.</summary>
public sealed record PublicPackageLimit(string FieldName, string Name, string Unit, long? Limit, string PeriodLabel);
public sealed record PublicPackage(Guid PackageId, string Name, string? Description, decimal? Price, string? BillingCycle,
    IReadOnlyList<PublicPackageLimit> Limits, PackagePromotionOffer? Promotion = null);
/// <summary>Only companies that chose a PUBLIC profile; nothing else about them.</summary>
public sealed record PublicMember(Guid CompanyId, string DisplayName);
public sealed record PublicLandingView(Guid TenantId, IReadOnlyList<PublicPackage> Packages, int ActiveMemberCount,
    IReadOnlyList<PublicMember> FeaturedMembers);

/// <summary>Anonymous association portal data owned by Company: packages on sale, the active member count and consenting members.</summary>
public interface IPublicLandingReader { Task<PublicLandingView> ReadAsync(Guid tenantId, int featuredLimit, CancellationToken ct); }

public sealed record GetPublicLandingQuery(Guid TenantId, int FeaturedLimit) : IRequest<PublicLandingView>;

public sealed class GetPublicLandingHandler(IPublicLandingReader reader, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<GetPublicLandingQuery, PublicLandingView>
{
    public const int MaxFeatured = 24;
    public Task<PublicLandingView> Handle(GetPublicLandingQuery request, CancellationToken ct) =>
        cache is null ? reader.ReadAsync(request.TenantId, Math.Clamp(request.FeaturedLimit, 0, MaxFeatured), ct)
            : cache.ReadAsync(request.TenantId.ToString("N"), "public-landing-v2", new { request.TenantId, Limit = Math.Clamp(request.FeaturedLimit, 0, MaxFeatured) }, 30,
                token => reader.ReadAsync(request.TenantId, Math.Clamp(request.FeaturedLimit, 0, MaxFeatured), token), ct);
}
