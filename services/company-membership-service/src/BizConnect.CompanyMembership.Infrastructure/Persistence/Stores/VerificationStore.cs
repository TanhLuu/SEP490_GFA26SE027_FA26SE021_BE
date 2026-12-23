using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;

/// <summary>Runs in the request's association scope held by <see cref="CompanyStore"/>.</summary>
public sealed class VerificationStore(CompanyMembershipDbContext db) : IVerificationStore
{
    public async Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search, DateTimeOffset now, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false, DateTimeOffset? submittedBefore = null)
    {
        var open = CompanyVerificationRules.Open;
        var query =
            from item in db.CompanyVerificationCases.AsNoTracking()join company in db.Companies.AsNoTracking()on item.CompanyId equals company.CompanyId
            select new
            {
                item,
                company
            };
        if (kind is not null)
            query = query.Where(x => x.item.Kind == kind);
        if (companyId is not null)
            query = query.Where(x => x.item.CompanyId == companyId);
        // Without a status the queue shows open cases; one company's view shows its whole case history.
        if (status is not null)
            query = query.Where(x => x.item.Status == status);
        else if (companyId is null)
            query = query.Where(x => open.Contains(x.item.Status));
        if (overdue)
            query = query.Where(x => x.item.Status == VerificationCaseStatus.AWAITING_OWNER && x.item.DueAt != null && x.item.DueAt <= now);
        if (review)
        {
            var awaitingReview = CompanyVerificationRules.AwaitingReview;
            query = query.Where(x => awaitingReview.Contains(x.item.Status));
        }

        // SubmittedAt is the latest submission of a case, so a resubmission starts the wait again.
        if (submittedBefore is not null)
            query = query.Where(x => x.item.Status == VerificationCaseStatus.SUBMITTED && x.item.SubmittedAt < submittedBefore);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Tax ids are encrypted: an exact 10-digit search uses the blind index, names use a case-insensitive match.
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var index = CompanyPersonalData.SearchIndex(search);
            query = query.Where(x => EF.Functions.ILike(x.company.DisplayName, pattern, "\\") || EF.Functions.ILike(x.company.LegalName, pattern, "\\") || EF.Property<string>(x.company, CompanyPersonalData.TaxIdIndex) == index);
        }

        var total = await query.CountAsync(ct);
        // Cases waiting for a decision come first (oldest submission first), then the rest by latest activity.
        var rows = await query.OrderBy(x => x.item.Status == VerificationCaseStatus.SUBMITTED ? 0 : 1).ThenBy(x => x.item.Status == VerificationCaseStatus.SUBMITTED ? x.item.SubmittedAt : null).ThenByDescending(x => x.item.UpdatedAt).ThenBy(x => x.item.CaseId).Skip((page - 1) * pageSize).Take(pageSize).Select(x => new
        {
            x.item,
            x.company.DisplayName,
            x.company.LegalName,
            // Opened by the account that owns the company, not by the platform or a Super Admin.
            Self = x.item.Kind == VerificationCaseKind.REVERIFICATION && x.item.Severity == VerificationSeverity.NOTICE && x.item.OpenedByAccountId != Guid.Empty && db.BusinessRegistrations.Any(r => r.CompanyId == x.item.CompanyId && r.Status == BusinessRegistrationStatus.APPROVED && r.ApplicantAccountId == x.item.OpenedByAccountId)
        }).ToArrayAsync(ct);
        return new(rows.Select(x => new VerificationCaseItem(x.item.CaseId, x.item.CompanyId, x.DisplayName, x.LegalName, x.item.Kind, x.item.Status, x.item.Severity, x.item.DueAt, CompanyVerificationRules.Overdue(x.item, now), x.item.SubmittedAt, x.item.CreatedAt, x.item.UpdatedAt, CompanyVerificationRules.ProposedFields(x.item), x.item.DecidedAt, x.Self)).ToArray(), page, pageSize, total);
    }

}
