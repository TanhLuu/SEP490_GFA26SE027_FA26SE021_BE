using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationRevenue.Queries.GetRevenue;
public sealed record AssociationRevenueQuery(DateOnly? FromDate = null, DateOnly? ToDate = null, Guid? TenantId = null, int Page = 1, int PageSize = 20) : IRequest<AssociationRevenueReport>;
