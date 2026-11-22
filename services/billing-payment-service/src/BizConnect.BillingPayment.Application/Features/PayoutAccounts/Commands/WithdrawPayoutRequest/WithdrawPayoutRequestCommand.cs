using BizConnect.BillingPayment.Application.Abstractions.Messaging;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
/// <summary>The Association Admin takes back the account request still waiting for a Super Admin.</summary>
public sealed record WithdrawPayoutRequestCommand(Guid TenantId, Guid? ExpectedVersion) : ICommand<PayoutSetupView>, ITenantMutation;
