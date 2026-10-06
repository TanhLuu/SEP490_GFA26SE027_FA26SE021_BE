using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Queries.GetQuotaOverrides;

public sealed record GetQuotaOverridesQuery(
    Guid TenantId) : IQuery<IReadOnlyList<TenantQuotaOverrideResponse>>;
