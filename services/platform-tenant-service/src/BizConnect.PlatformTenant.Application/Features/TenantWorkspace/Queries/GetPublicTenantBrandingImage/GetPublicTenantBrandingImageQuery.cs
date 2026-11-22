using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicTenantBrandingImage;
public sealed record GetPublicTenantBrandingImageQuery(string Subdomain, bool Favicon) : IQuery<TenantBrandingImage>;
