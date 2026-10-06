using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrent;

public sealed record GetCurrentQuery(
    Guid TenantId) : IQuery<SubscriptionResponse>;
