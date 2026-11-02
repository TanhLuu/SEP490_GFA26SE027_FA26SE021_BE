using MediatR;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadInsights;
public sealed class ReadInsightsQueryHandler(IInsightsStore store) : IRequestHandler<ReadInsightSnapshotQuery, IReadOnlyList<InsightMetric>>, IRequestHandler<ReadInsightEvidenceQuery, InsightEvidencePage>
{
    public Task<IReadOnlyList<InsightMetric>> Handle(ReadInsightSnapshotQuery r, CancellationToken ct)
    {
        if (r.Start.Offset != TimeSpan.Zero || r.End.Offset != TimeSpan.Zero || !BizConnect.Time.VietnamTime.IsDayStart(r.Start) || r.End - r.Start != TimeSpan.FromDays(1))
            throw new ArgumentException("Invalid day.");
        return store.InSnapshotAsync<IReadOnlyList<InsightMetric>>(async (captured, token) =>
        {
            var current = r.Start <= captured && captured < r.End;
            var rows = new List<InsightMetric>();
            void Add(string code, decimal value, string dimension = "NONE", Guid? id = null, string? label = null) => rows.Add(new(InsightsRules.Producer, code, r.Tenant, dimension, id, label, value, r.Start, r.End, captured));
            if (r.Tenant is null)
                throw new ArgumentException("Tenant scope required.");
            if (current)
            {
                Add("INVOICE_PAID", await store.StatusCountAsync(r.Tenant.Value, InvoiceStatus.PAID, token));
                Add("INVOICE_UNPAID", await store.StatusCountAsync(r.Tenant.Value, InvoiceStatus.ISSUED, token));
            }

            // Sum successful verified allocations, not invoice face values or provider intent.
            var collected = await store.CollectedAsync(r.Tenant.Value, r.Start, r.End, token);
            if (collected.HasValue)
                Add("PAYMENT_COLLECTED", collected.Value);
            return rows;
        }, ct);
    }

    public async Task<InsightEvidencePage> Handle(ReadInsightEvidenceQuery r, CancellationToken ct)
    {
        if (r.Size is < 1 or > 100 || r.Tenant == Guid.Empty || r.After == Guid.Empty)
            throw new ArgumentException("Invalid evidence page.");
        if (r.Tenant is null || r.Channel != "invoice-history")
            throw new ArgumentException("Unsupported evidence channel.");
        var source = await store.HistoryAsync(r.Tenant.Value, r.After, r.Size, ct);
        return InsightsRules.Page(source.Select(h => (h.InvoiceStatusHistoryId, InsightsRules.Evidence(r.Channel, h.InvoiceStatusHistoryId, r.Tenant, "PAYMENT", "Invoice_" + h.ToStatus, "Invoice", h.InvoiceId, h.ChangedAt))).ToArray(), r.Size);
    }
}
