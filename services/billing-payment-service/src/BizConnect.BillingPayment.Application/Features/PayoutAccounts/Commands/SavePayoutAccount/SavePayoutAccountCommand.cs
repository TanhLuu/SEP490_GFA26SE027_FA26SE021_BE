using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
/// <summary>TenantId null = platform account (Super Admin, effective at once); otherwise the association's request (its Association Admin), effective once a Super Admin approves it.</summary>
public sealed record SavePayoutAccountCommand(Guid? TenantId, PayoutAccountInput Input) : ICommand<PayoutSetupView>, IOptionalTenantMutation;
