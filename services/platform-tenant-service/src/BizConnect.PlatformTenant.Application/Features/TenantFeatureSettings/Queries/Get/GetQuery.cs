using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.Get;

public sealed record GetQuery(
    Guid TenantId) : IQuery<EffectiveEntitlementsResponse>;
