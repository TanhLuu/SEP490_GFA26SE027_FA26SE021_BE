using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.TenantUsage.Queries.GetTenantUsage;
public sealed record GetTenantUsageQuery(Guid TenantId) : IRequest<object>;
