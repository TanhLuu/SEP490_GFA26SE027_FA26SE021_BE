using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.UnitTests;

// Test-only LINQ implementations. Production queries stay in CompanyStore.
public sealed partial class MemoryStore
{
    public async Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class =>
        (await ListAsync(predicate, ct)).Count;

    public Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct) =>
        FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == id, ct);

    public async Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct) =>
        await FindAsync<Company>(x => x.TaxId == taxId && (exceptCompanyId == null || x.CompanyId != exceptCompanyId), ct) is not null;

    public async Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct) =>
        (await ListAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant, ct)).Select(KnowledgeDocumentView.From).ToArray();

    public async Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search,
        DateTimeOffset now, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false)
    {
        Rules.Require(kind is null || Enum.IsDefined(kind.Value), 400, "INVALID_KIND");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var cases = await ListAsync<CompanyVerificationCase>(x => companyId == null || x.CompanyId == companyId, ct);
        var ids = cases.Select(x => x.CompanyId).Distinct().ToArray();
        var companies = (await ListAsync<Company>(x => ids.Contains(x.CompanyId), ct)).ToDictionary(x => x.CompanyId);
        var rows = cases.Where(x => (kind == null || x.Kind == kind)
                && (status == null ? companyId != null || CompanyVerificationRules.IsOpen(x.Status) : x.Status == status)
                && (!overdue || CompanyVerificationRules.Overdue(x, now)) && companies.ContainsKey(x.CompanyId)
                && (!review || CompanyVerificationRules.AwaitingReview.Contains(x.Status))
                && (string.IsNullOrWhiteSpace(search) || companies[x.CompanyId].DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || companies[x.CompanyId].LegalName.Contains(search, StringComparison.OrdinalIgnoreCase) || companies[x.CompanyId].TaxId == search))
            .OrderBy(x => CompanyVerificationRules.AwaitingReview.Contains(x.Status) ? 0 : 1)
            .ThenBy(x => CompanyVerificationRules.AwaitingReview.Contains(x.Status) ? x.SubmittedAt : null)
            .ThenByDescending(x => x.UpdatedAt).ThenBy(x => x.CaseId).ToArray();
        return new(rows.Skip((page - 1) * pageSize).Take(pageSize).Select(x => new VerificationCaseItem(x.CaseId, x.CompanyId,
            companies[x.CompanyId].DisplayName, companies[x.CompanyId].LegalName, x.Kind, x.Status, x.Severity, x.DueAt,
            CompanyVerificationRules.Overdue(x, now), x.SubmittedAt, x.CreatedAt, x.UpdatedAt, CompanyVerificationRules.ProposedFields(x)))
            .ToArray(), page, pageSize, rows.Length);
    }
}
