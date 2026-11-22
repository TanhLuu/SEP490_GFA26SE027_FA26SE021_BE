using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantBrandingImage;
public sealed record GetTenantBrandingImageQuery(Guid TenantId, bool Favicon) : IQuery<TenantBrandingImage>;
