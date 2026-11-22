using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
namespace BizConnect.BillingPayment.Infrastructure.External;
public sealed class MerchantReadiness(IPayOsRuntime runtime, IPayOsSecretResolver secrets)
{
    public async Task EnsureAsync(PayoutAccount account, CancellationToken ct)
    {
        var destination = await runtime.DestinationAsync(account.MerchantId, PayoutReferences.Of(account.PayoutAccountId), ct);
        var keys = await secrets.ResolveAsync(destination.SecretReference, ct);
        BillingActor.Require(keys.ClientId == destination.ClientId, 422, "PAYOS_DESTINATION_INVALID");
    }
}
