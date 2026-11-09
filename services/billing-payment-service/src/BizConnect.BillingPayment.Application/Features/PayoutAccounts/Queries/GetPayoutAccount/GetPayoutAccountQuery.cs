using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
public sealed record GetPayoutAccountQuery(Guid? TenantId) : IQuery<PayoutAccountView>;
