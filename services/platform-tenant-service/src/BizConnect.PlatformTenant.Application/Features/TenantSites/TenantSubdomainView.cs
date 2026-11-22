

namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
/// <summary>SuggestedSubdomain: only while none is set, from the short name (else the tenant code), free and not reserved.</summary>
public sealed record TenantSubdomainView(Guid TenantId, string TenantCode, string? Subdomain, long Version, string? ShortName = null, string? SuggestedSubdomain = null, bool CanManageSubdomain = false);
