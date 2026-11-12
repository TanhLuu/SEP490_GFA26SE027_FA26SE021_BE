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
        if (r.Tenant is null || r.Channel is not ("invoice-history" or "payout-review"))
            throw new ArgumentException("Unsupported evidence channel.");
        if (r.Channel == "payout-review")
            return await PayoutReviewsAsync(r, ct);
        var source = await store.HistoryAsync(r.Tenant.Value, r.After, r.Size, ct);
        return InsightsRules.Page(source.Select(h => (h.InvoiceStatusHistoryId, InsightsRules.Evidence(r.Channel, h.InvoiceStatusHistoryId, r.Tenant, "PAYMENT", "Invoice_" + h.ToStatus, "Invoice", h.InvoiceId, h.ChangedAt))).ToArray(), r.Size);
    }

    /// <summary>
    /// Who submitted each receiving account and who approved or rejected it (withdrawals have no recorded actor). Each account
    /// yields up to four facts (submitted, decided, latest lock, latest unlock), so a page covers a quarter as many accounts;
    /// every fact is immutable once it exists.
    /// </summary>
    private async Task<InsightEvidencePage> PayoutReviewsAsync(ReadInsightEvidenceQuery r, CancellationToken ct)
    {
        var accounts = Math.Max(1, r.Size / 4);
        var rows = await store.PayoutReviewsAsync(r.Tenant!.Value, r.After, accounts, ct);
        var page = rows.Take(accounts).ToArray();
        var items = new List<InsightEvidence>();
        foreach (var a in page)
        {
            items.Add(InsightsRules.Evidence(r.Channel, InsightsRules.Part(a.PayoutAccountId, "SUBMITTED"), r.Tenant, "ADMIN", "PayoutAccount_SUBMITTED", "PayoutAccount", a.PayoutAccountId, a.SubmittedAt!.Value, a.SubmittedBy));
            if (a.ReviewStatus is PayoutReviewStatus.APPROVED or PayoutReviewStatus.REJECTED && a.ReviewedAt is { } reviewed)
                items.Add(InsightsRules.Evidence(r.Channel, InsightsRules.Part(a.PayoutAccountId, "REVIEWED"), r.Tenant, "ADMIN", "PayoutAccount_" + a.ReviewStatus, "PayoutAccount", a.PayoutAccountId, reviewed, a.ReviewedBy));
            else if (a.ReviewStatus == PayoutReviewStatus.WITHDRAWN)
                items.Add(InsightsRules.Evidence(r.Channel, InsightsRules.Part(a.PayoutAccountId, "WITHDRAWN"), r.Tenant, "ADMIN", "PayoutAccount_WITHDRAWN", "PayoutAccount", a.PayoutAccountId, a.UpdatedAt));
            // Each lock and unlock is its own fact: the time is part of its id, so a later lock never rewrites an earlier one.
            if (a.LockedAt is { } locked)
                items.Add(InsightsRules.Evidence(r.Channel, InsightsRules.Part(a.PayoutAccountId, "LOCKED:" + locked.ToUnixTimeMilliseconds()), r.Tenant, "ADMIN", "PayoutAccount_LOCKED", "PayoutAccount", a.PayoutAccountId, locked, a.LockedBy));
            if (a.UnlockedAt is { } unlocked)
                items.Add(InsightsRules.Evidence(r.Channel, InsightsRules.Part(a.PayoutAccountId, "UNLOCKED:" + unlocked.ToUnixTimeMilliseconds()), r.Tenant, "ADMIN", "PayoutAccount_UNLOCKED", "PayoutAccount", a.PayoutAccountId, unlocked, a.UnlockedBy));
        }
        return new(items, rows.Length > accounts ? page[^1].PayoutAccountId : null);
    }
}
