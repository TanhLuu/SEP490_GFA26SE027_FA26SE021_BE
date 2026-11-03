using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;
public sealed class BillingStatusReconcilePurchaseCommandHandler(BillingInvoiceStatusHandlerActions billingInvoiceStatusHandlerActions) : IRequestHandler<BillingStatusReconcilePurchaseCommand>
{
    public Task Handle(BillingStatusReconcilePurchaseCommand request, CancellationToken ct) => billingInvoiceStatusHandlerActions.BillingStatusReconcilePurchaseAsync(request.subscriptionId, ct);
}
