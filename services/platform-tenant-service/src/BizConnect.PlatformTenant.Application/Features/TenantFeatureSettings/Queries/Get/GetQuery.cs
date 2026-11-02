using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.Get;
public sealed record GetQuery(Guid TenantId) : IQuery<EffectiveEntitlementsResponse>;
