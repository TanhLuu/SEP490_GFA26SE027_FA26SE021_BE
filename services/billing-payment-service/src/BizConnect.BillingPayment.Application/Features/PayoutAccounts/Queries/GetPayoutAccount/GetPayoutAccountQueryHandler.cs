using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
public sealed class GetPayoutAccountQueryHandler(PayoutAccountActions access, IPayoutAccountStore store) : IRequestHandler<GetPayoutAccountQuery, PayoutAccountView>
{
    public async Task<PayoutAccountView> Handle(GetPayoutAccountQuery request, CancellationToken ct) { access.Authorize(request.TenantId); return PayoutAccountActions.View(await store.LatestAsync(request.TenantId, ct)); }
}
