using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBranding;
public sealed record GetBrandingQuery(Guid TenantId) : IQuery<TenantBrandingResponse>;
