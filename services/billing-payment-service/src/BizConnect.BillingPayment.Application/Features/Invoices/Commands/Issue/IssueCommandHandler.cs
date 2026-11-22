using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;
public sealed class IssueCommandHandler(PaymentCancellationActions cancellation, IInvoiceStore storeInvoiceStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<IssueCommand, InvoiceResultV1>
{
    public async Task<InvoiceResultV1> Handle(IssueCommand command, CancellationToken ct)
    {
        var tenant = command.Tenant;
        var id = command.Id;
        var target = command.Target;
        var request = command.Request;
        Require(request.Version is >= 0, 400, "INVOICE_VERSION_REQUIRED");
        VerifiedCheckoutClosure? closure = null;
        if (target == InvoiceStatus.VOID)
        {
            var before = await storeInvoiceStore.ByIdAsync(id, tenant, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
            PaymentRules.Receiver(actor.Identity, before);
            Require(before.Version == request.Version, 409, "INVOICE_VERSION_CONFLICT");
            Require(before.Status is InvoiceStatus.DRAFT or InvoiceStatus.ISSUED && before.PaidAmount == 0, 409, "INVALID_INVOICE_TRANSITION");
            closure = await cancellation.PrepareReceivableAsync(before, ct);
        }
        return await storeInvoiceStore.InInvoiceTransactionAsync(id, async () =>
        {
            var invoice = await storeInvoiceStore.ByIdAsync(id, tenant, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
            if (target == InvoiceStatus.VOID)
                BizConnect.BillingPayment.Application.Features.Payments.PaymentRules.Receiver(actor.Identity, invoice);
            else
            {
                actor.Association(tenant);
                Require(invoice.SourceType != InvoiceSourceType.PLATFORM_SUBSCRIPTION, 403, "PLATFORM_INVOICE_ADMINISTRATION_FORBIDDEN");
            }

            if (closure is not null)
                await cancellation.ApplyClosureAsync(invoice, closure, ct);
            if (target == InvoiceStatus.ISSUED)
            {
                Policy(() =>
                {
                    InvoiceRules.ValidateDraftForIssue(invoice);
                    return true;
                });
            }

            var changed = Policy(() => InvoiceRules.Transition(invoice, target, request.Version!.Value, clock.GetUtcNow(), ActorType.ACCOUNT, actor.Identity!.AccountId, target == InvoiceStatus.VOID ? invoice.PayeeType == PayeeType.PLATFORM ? "Nền tảng hủy hóa đơn chưa thanh toán." : "Hiệp hội hủy hóa đơn chưa thanh toán." : "Hiệp hội phát hành hóa đơn."));
            storeInvoiceStore.AddHistory(changed);
            storeInvoiceStore.AddEvent(InvoiceEvents.Changed(invoice, changed));
            if (target == InvoiceStatus.ISSUED && invoice.SourceType == InvoiceSourceType.MEMBERSHIP_FEE)
                storeInvoiceStore.AddEvent(InvoiceEvents.Issued(invoice));
            await storeInvoiceStore.SaveAsync(ct);
            return View(invoice);
        }, ct);
    }
}
