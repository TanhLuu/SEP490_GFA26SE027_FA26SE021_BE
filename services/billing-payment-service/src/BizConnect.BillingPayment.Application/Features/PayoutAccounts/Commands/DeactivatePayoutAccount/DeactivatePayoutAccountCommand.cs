using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
public sealed record DeactivatePayoutAccountCommand(Guid TenantId, Guid? ExpectedVersion) : ICommand<PayoutAccountView>, ITenantMutation;
