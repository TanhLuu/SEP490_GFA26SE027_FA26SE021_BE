using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Queries.GetFeatureOverrides;

public sealed record GetFeatureOverridesQuery(
    Guid TenantId) : IQuery<IReadOnlyList<TenantFeatureOverrideResponse>>;
