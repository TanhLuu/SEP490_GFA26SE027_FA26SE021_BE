using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetAvailability;
public sealed record GetAvailabilityQuery : IQuery<PayoutAvailability>;
