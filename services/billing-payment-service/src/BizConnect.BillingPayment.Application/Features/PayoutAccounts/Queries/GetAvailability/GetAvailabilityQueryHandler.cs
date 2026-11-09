using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetAvailability;
/// <summary>Whether the platform can take payments: onboarding only needs yes/no, never merchant details.</summary>
public sealed class GetAvailabilityQueryHandler(IPayoutAccountStore store) : IRequestHandler<GetAvailabilityQuery, PayoutAvailability>
{
    public async Task<PayoutAvailability> Handle(GetAvailabilityQuery request, CancellationToken ct)
    {
        var available = await store.ActiveAsync(null, ct) is not null;
        return new(available, available ? "PAYOS" : null, available ? "PayOS" : null);
    }
}
