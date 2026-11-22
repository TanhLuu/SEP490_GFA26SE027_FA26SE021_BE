using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationBillingOverview.Queries.GetOverview;
public sealed record AssociationBillingOverviewQuery(Guid TenantId) : IRequest<AssociationBillingOverview>;
