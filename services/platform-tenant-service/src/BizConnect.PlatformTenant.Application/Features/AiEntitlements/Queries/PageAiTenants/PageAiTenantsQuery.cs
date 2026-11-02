using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements.Queries.PageAiTenants;
public sealed record PageAiTenantsQuery(Guid? After, int Size) : IRequest<IReadOnlyList<Guid>>;
