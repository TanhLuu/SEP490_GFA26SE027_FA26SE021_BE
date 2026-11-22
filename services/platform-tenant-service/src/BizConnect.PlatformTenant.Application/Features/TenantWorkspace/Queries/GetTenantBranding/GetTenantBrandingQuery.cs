using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantBranding;
public sealed record GetTenantBrandingQuery(Guid TenantId) : IQuery<TenantBrandingResponse>;
