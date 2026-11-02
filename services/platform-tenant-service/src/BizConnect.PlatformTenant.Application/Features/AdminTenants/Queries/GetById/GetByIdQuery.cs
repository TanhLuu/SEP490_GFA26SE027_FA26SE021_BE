using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetById;
public sealed record GetByIdQuery(Guid TenantId) : IQuery<TenantDetailResponse>;
