using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
/// <summary>A Super Admin approves (the account starts receiving at once) or rejects, with a reason, an association's account request.</summary>
public sealed record ReviewPayoutAccountCommand(Guid PayoutAccountId, bool Approve, string? Reason, Guid? ExpectedVersion) : ICommand<PayoutAccountView>;
