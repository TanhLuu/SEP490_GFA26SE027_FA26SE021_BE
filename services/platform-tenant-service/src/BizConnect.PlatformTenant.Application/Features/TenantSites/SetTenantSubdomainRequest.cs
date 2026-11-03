namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
public sealed record SetTenantSubdomainRequest(string? Subdomain, long ExpectedVersion);
