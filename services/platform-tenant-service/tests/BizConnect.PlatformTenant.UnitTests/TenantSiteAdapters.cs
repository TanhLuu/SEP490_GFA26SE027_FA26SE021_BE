using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests;
internal sealed class TenantSiteHandlers(ITenantSiteStore store, ITenantSiteSettings settings, TimeProvider clock, BizConnect.Caching.IReadCache? cache = null, ITenantSiteWriteStore? writes = null)
{
    private readonly HandlerTestScope scope = new(store, settings, clock, cache, writes);
    public Task<TenantSiteView> Handle(GetTenantSiteQuery request, CancellationToken ct) => scope.Create<BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite.GetTenantSiteQueryHandler>().Handle(request, ct);
    public Task<TenantSubdomainView> Handle(GetTenantSubdomainQuery request, CancellationToken ct) => scope.Create<BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSubdomain.GetTenantSubdomainQueryHandler>().Handle(request, ct);
    public Task<TenantSubdomainView> Handle(SetTenantSubdomainCommand request, CancellationToken ct) => scope.Create<BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain.SetTenantSubdomainCommandHandler>().Handle(request, ct);
}
