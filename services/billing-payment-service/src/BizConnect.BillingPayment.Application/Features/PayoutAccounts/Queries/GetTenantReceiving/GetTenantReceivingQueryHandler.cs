using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetTenantReceiving;
/// <summary>Whether the association has an approved account in use, asked before something with a fee is offered or sold.</summary>
public sealed class GetTenantReceivingQueryHandler(IPayoutAccountStore store, IBillingServiceActor caller) : IRequestHandler<GetTenantReceivingQuery, TenantReceiving>
{
    public async Task<TenantReceiving> Handle(GetTenantReceivingQuery request, CancellationToken ct)
    {
        if (request.Source == InvoiceSourceType.EVENT_FEE)
            caller.EventFeeCaller(request.TenantId, "billing.event-fee.read");
        else
            caller.MembershipCaller(request.TenantId, "billing.membership-fee.read");
        return new(await store.ActiveAsync(request.TenantId, ct) is not null);
    }
}
