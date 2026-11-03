using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentDestinationBindSnapshot;
public sealed record PaymentDestinationBindSnapshotCommand(PaymentIntent intent, string reference, TenantPaymentConfiguration? config, Guid? payee, PaymentProvider provider) : IRequest<MediatR.Unit>;
