using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotaPolicy;
public sealed record GetQuotaPolicyQuery(Guid TenantId, string Code) : IRequest<QuotaPolicy>;
