using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetById;

public sealed record GetByIdQuery(
    Guid TenantId) : IQuery<TenantDetailResponse>;
