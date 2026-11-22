using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.LockPayoutAccount;
/// <summary>A Super Admin locks an association's approved account (it stops receiving at once, no reason needed) or unlocks it.</summary>
public sealed record LockPayoutAccountCommand(Guid PayoutAccountId, bool Lock, Guid? ExpectedVersion) : ICommand<PayoutAccountView>;
