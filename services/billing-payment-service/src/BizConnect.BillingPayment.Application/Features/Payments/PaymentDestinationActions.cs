using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Features.Payments;
public sealed class PaymentDestinationActions(IPayOsRuntime runtime, IPayoutAccountSource accounts)
{
    public Task<PaymentProvider> ProviderAsync(PaymentIntent intent, CancellationToken ct) => Task.FromResult(PaymentProvider.PAYOS);
    public async Task<PayOsDestination> ResolveAsync(PaymentIntent intent, CancellationToken ct)
    {
        var account = await accounts.FindAsync(intent.PayoutAccountId, ct) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        BillingActor.Require(account.MerchantId == intent.DestinationReferenceSnapshot, 422, "PAYMENT_DESTINATION_CHANGED");
        return await runtime.DestinationAsync(account.MerchantId, PayoutReferences.Of(account.PayoutAccountId), ct);
    }

    /// <summary>Whether PayOS still pays the checkout into the bank account the Super Admin approved.</summary>
    public async Task<bool> PaysApprovedAccountAsync(PaymentIntent intent, PayOsBankAccount? reported, CancellationToken ct) =>
        reported is null || await accounts.FindAsync(intent.PayoutAccountId, ct) is not { } account || PayoutBankRules.Same(account, reported);
}
