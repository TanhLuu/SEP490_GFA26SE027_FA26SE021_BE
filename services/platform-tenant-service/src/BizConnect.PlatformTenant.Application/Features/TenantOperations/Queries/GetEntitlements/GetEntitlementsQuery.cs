using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetEntitlements;

public sealed record GetEntitlementsQuery(
    Guid TenantId) : IQuery<EffectiveEntitlementsResponse>;
