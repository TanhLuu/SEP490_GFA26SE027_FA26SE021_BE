using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees;
/// <param name="keepCollected">The whole event is cancelled: fees already collected stay with the association (no refund) instead of blocking it.</param>
public sealed record PaymentCancelEventFeesCommand(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, IBillingServiceActor caller, bool keepCollected = false) : IRequest<MediatR.Unit>;
