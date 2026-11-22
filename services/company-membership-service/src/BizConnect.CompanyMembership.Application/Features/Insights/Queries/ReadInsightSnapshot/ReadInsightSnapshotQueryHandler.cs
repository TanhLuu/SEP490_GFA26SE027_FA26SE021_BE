using MediatR;
using BizConnect.CompanyMembership.Domain.Enums;

using BizConnect.CompanyMembership.Application.Features.Insights;
namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightSnapshot;
public sealed class ReadInsightSnapshotQueryHandler(IInsightsStore store) : IRequestHandler<ReadInsightSnapshotQuery, IReadOnlyList<InsightMetric>>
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
            Add("MEMBERSHIP_CREATED", await store.CreatedCountAsync(r.Tenant.Value, r.Start, r.End, token));
            if (current)
            {
                Add("MEMBERSHIP_ACTIVE", await store.StatusCountAsync(r.Tenant.Value, MembershipStatus.ACTIVE, token));
                Add("MEMBERSHIP_SUSPENDED", await store.StatusCountAsync(r.Tenant.Value, MembershipStatus.SUSPENDED, token));
                var packages = await store.PackageCountsAsync(r.Tenant.Value, token);
                if (packages.Length > 100)
                    throw new InvalidOperationException("Dimension limit exceeded.");
                foreach (var package in packages)
                    Add("MEMBERSHIP_ACTIVE", package.Count, "PACKAGE", package.PackageId, package.Name);
            }

            return rows;
        }, ct);
    }
}
