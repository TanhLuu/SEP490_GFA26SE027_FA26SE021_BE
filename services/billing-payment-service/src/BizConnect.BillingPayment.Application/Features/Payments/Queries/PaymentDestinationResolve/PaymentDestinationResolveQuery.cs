using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve;
public sealed record PaymentDestinationResolveQuery(PaymentIntent intent) : IRequest<PayOsDestination>;
