using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutReviews;
public sealed class GetPayoutReviewsQueryHandler(PayoutAccountActions access, IPayoutAccountStore store) : IRequestHandler<GetPayoutReviewsQuery, IReadOnlyList<PayoutAccountView>>
{
    public async Task<IReadOnlyList<PayoutAccountView>> Handle(GetPayoutReviewsQuery request, CancellationToken ct)
    {
        access.Authorize(null);
        // History-only rows (no keys, never submitted) only keep old checkouts readable; they are not requests.
        return (await store.ListAsync(request.TenantId, request.Status, 200, ct, everyTenant: request.TenantId is null))
            .Where(a => a.SubmittedAt is not null || a.CredentialCiphertext.Length > 0)
            .Select(PayoutAccountActions.View).ToArray();
    }
}
