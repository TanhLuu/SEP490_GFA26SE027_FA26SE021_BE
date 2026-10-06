using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetUsage;

public sealed record GetUsageQuery(
    Guid TenantId,
    Guid? QuotaId,
    DateTimeOffset? PeriodStart,
    DateTimeOffset? PeriodEnd) : IQuery<IReadOnlyList<TenantUsageResponse>>;
