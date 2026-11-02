using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPaymentActivity;
public sealed record GetPaymentActivityQuery(Guid CompanyId) : IRequest<CompanyPaymentActivity?>;
public sealed record CompanyPaymentActivity(Guid ResourceId, string Status, long Version);
