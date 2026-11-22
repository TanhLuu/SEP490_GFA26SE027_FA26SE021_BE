using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
public sealed class GetPayoutAccountQueryHandler(PayoutAccountActions access, IPayoutAccountStore store) : IRequestHandler<GetPayoutAccountQuery, PayoutSetupView>
{
    public async Task<PayoutSetupView> Handle(GetPayoutAccountQuery request, CancellationToken ct)
    {
        access.Authorize(request.TenantId);
        return PayoutAccountActions.Setup(await store.ListAsync(request.TenantId, null, 50, ct));
    }
}
