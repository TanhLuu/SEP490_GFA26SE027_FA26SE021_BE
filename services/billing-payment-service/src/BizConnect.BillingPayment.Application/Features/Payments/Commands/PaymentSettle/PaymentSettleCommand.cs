using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSettle;
public sealed record PaymentSettleCommand(Guid requestId, VerifiedPayment result, bool notification) : IRequest<PaymentIntentView>;
