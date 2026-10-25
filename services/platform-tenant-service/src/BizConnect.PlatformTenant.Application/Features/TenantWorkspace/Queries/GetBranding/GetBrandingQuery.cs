using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBranding;

public sealed record GetBrandingQuery(
    Guid TenantId) : IQuery<TenantBrandingResponse>;
