using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
/// <summary>TenantId null = platform account (Super Admin); otherwise the association's account (its Association Admin).</summary>
public sealed record SavePayoutAccountCommand(Guid? TenantId, PayoutAccountInput Input) : ICommand<PayoutAccountView>, IOptionalTenantMutation;
