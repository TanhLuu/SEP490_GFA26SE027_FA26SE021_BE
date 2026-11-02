using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;
public sealed class CreateCommandHandler(IInvoiceStore storeInvoiceStore, IInvoiceSourceStore storeInvoiceSourceStore, IBillingServiceActor serviceActor, TimeProvider clock) : IRequestHandler<CreateCommand, MembershipFeeInvoiceOutcome>
{
    public Task<MembershipFeeInvoiceOutcome> Handle(CreateCommand command, CancellationToken ct)
    {
        var request = command.Request;
        serviceActor.PlatformCaller(request.TenantId, "billing.platform-subscription.create");
        Require(request.SubscriptionId != Guid.Empty && request.PlanVersionId != Guid.Empty && request.DueAt != default && ConfigurationRules.Amount(request.Amount) && request.BillingPeriod is "MONTHLY" or "YEARLY" && request.Operation is "INITIAL" or "RENEW" or "CHANGE_PLAN", 400, "INVALID_PLATFORM_SUBSCRIPTION_REQUEST");
        var due = InvoiceRules.Utc(request.DueAt);
        var description = $"Platform {request.Operation} {request.BillingPeriod}; PlanVersion {request.PlanVersionId:D}";
        return storeInvoiceSourceStore.InSourceTransactionAsync<MembershipFeeInvoiceOutcome>(InvoiceSourceType.PLATFORM_SUBSCRIPTION, request.SubscriptionId, request.TenantId, async () =>
        {
            var existing = await storeInvoiceSourceStore.BySourceAsync(InvoiceSourceType.PLATFORM_SUBSCRIPTION, request.SubscriptionId, null, ct);
            Require(existing.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
            if (existing.Count == 1)
            {
                var invoice = existing[0];
                var lines = await storeInvoiceStore.LinesAsync(invoice.InvoiceId, ct);
                Require(invoice.TenantId == request.TenantId && invoice.PayerType == PayerType.TENANT && invoice.PayerId == request.TenantId && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId == null && invoice.DueAt == due && invoice.TotalAmount == request.Amount && invoice.Subtotal == request.Amount && lines.Count == 1 && lines[0].SourceType == "PLATFORM_PLAN_VERSION" && lines[0].SourceId == request.PlanVersionId && lines[0].DescriptionSnapshot == description && lines[0].Quantity == 1 && lines[0].UnitPrice == request.Amount && lines[0].Amount == request.Amount, 409, "SOURCE_IDEMPOTENCY_CONFLICT");
                return new(false, View(invoice));
            }

            var now = InvoiceRules.Utc(clock.GetUtcNow());
            var draft = Policy(() => InvoiceRules.CreateDraft(InvoiceSourceType.PLATFORM_SUBSCRIPTION, request.SubscriptionId, new(request.TenantId, PayerType.TENANT, request.TenantId, PayeeType.PLATFORM, null), [new(description, 1, request.Amount, "PLATFORM_PLAN_VERSION", request.PlanVersionId)], due, now, ActorType.SYSTEM, null));
            var issued = Policy(() => InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, now, ActorType.SYSTEM, null, "Platform subscription issued"));
            storeInvoiceSourceStore.AddInvoice(draft.Invoice, draft.Lines, draft.InitialHistory);
            storeInvoiceStore.AddHistory(issued);
            storeInvoiceStore.AddEvent(InvoiceEvents.Changed(draft.Invoice, issued));
            await storeInvoiceStore.SaveAsync(ct);
            return new(true, View(draft.Invoice));
        }, ct);
    }
}
