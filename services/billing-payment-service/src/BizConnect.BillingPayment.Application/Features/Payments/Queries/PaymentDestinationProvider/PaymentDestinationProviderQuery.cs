using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationProvider;
public sealed record PaymentDestinationProviderQuery(PaymentIntent intent) : IRequest<PaymentProvider>;
