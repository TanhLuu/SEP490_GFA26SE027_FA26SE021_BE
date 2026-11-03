using MediatR;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.PublicLanding.Queries.GetPublicLanding;
public sealed class GetPublicLandingQueryHandler(IPublicLandingStore store, ISender promotions, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<GetPublicLandingQuery, PublicLandingView>
{
    public const int MaxFeatured = 24;
    public Task<PublicLandingView> Handle(GetPublicLandingQuery request, CancellationToken ct) => cache is null ? ReadAsync(request.TenantId, Math.Clamp(request.FeaturedLimit, 0, MaxFeatured), ct) : cache.ReadAsync(request.TenantId.ToString("N"), "public-landing-v2", new { request.TenantId, Limit = Math.Clamp(request.FeaturedLimit, 0, MaxFeatured) }, 30, token => ReadAsync(request.TenantId, Math.Clamp(request.FeaturedLimit, 0, MaxFeatured), token), ct);
    private async Task<PublicLandingView> ReadAsync(Guid tenant, int featuredLimit, CancellationToken ct)
    {
        var packages = await store.PackagesAsync(tenant, ct);
        await promotions.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionHydrate.PromotionHydrateCommand(packages), ct);
        var versions = packages.Where(x => x.CurrentVersionId != null).Select(x => x.CurrentVersionId!.Value).ToArray();
        var offers = await store.VersionsAsync(versions, ct);
        var featured = await store.FeaturedAsync(tenant, featuredLimit, ct);
        var views = packages.Select(p => new PublicPackage(p.PackageId, p.Name, p.Description, p.Price, p.BillingCycle, offers.TryGetValue(p.CurrentVersionId ?? Guid.Empty, out var version) ? PackageAllowances.Rules.Where(rule => rule.Limit(version) != 0).Select(rule => new PublicPackageLimit(rule.FieldName, rule.Name, rule.Unit, rule.Limit(version), rule.PeriodLabel)).ToArray() : [], p.Promotion)).ToArray();
        return new(tenant, views, await store.ActiveCountAsync(tenant, ct), featured);
    }
}
