using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.LoadInvoiceDetail;
public sealed class InvoiceDetailQueryHandler(IInvoiceStore storeInvoiceStore) : IRequestHandler<InvoiceDetailQuery, InvoiceDetail>
{
    public async Task<InvoiceDetail> Handle(InvoiceDetailQuery command, CancellationToken ct)
    {
        var invoice = command.invoice;
        var lines = await storeInvoiceStore.LinesAsync(invoice.InvoiceId, ct);
        var history = await storeInvoiceStore.HistoryAsync(invoice.InvoiceId, ct);
        return new(View(invoice), lines.Select(x => new InvoiceLineView(x.InvoiceLineId, x.DescriptionSnapshot, x.Quantity, x.UnitPrice, x.Amount, x.SourceType, x.SourceId)).ToArray(), history.Select(x => new InvoiceHistoryView(x.InvoiceStatusHistoryId, x.FromStatus, x.ToStatus, x.Reason, x.ChangedByType, x.ChangedById, x.ChangedAt)).ToArray());
    }
}
