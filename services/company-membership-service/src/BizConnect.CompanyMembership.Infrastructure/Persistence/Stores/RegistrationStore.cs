using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;

/// <summary>Runs in the request's association scope held by <see cref="CompanyStore"/>.</summary>
public sealed class RegistrationStore(CompanyMembershipDbContext db) : IRegistrationStore
{
    public async Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct, DateTimeOffset? submittedBefore = null)
    {
        var query = db.BusinessRegistrations.AsNoTracking().AsQueryable();
        if (status is not null)
            query = query.Where(x => x.Status == status);
        // Without a search this is the review queue; a search looks through every registration, drafts included,
        // so a tax ID can be traced to whoever holds it and to every other registration that carries it.
        else if (string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.Status == BusinessRegistrationStatus.SUBMITTED || x.Status == BusinessRegistrationStatus.NEED_MORE_INFO);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var taxIndex = CompanyPersonalData.SearchIndex(search);
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId && (EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || EF.Functions.ILike(c.LegalName, pattern, "\\") || EF.Functions.ILike(c.DisplayName, pattern, "\\"))));
        }

        // SubmittedAt is the first submission; the platform's wait counts from the latest one, kept in the history.
        var waiting = query.Select(x => new
        {
            registration = x,
            last = db.BusinessRegistrationHistories.Where(h => h.RegistrationId == x.RegistrationId && h.ToStatus == BusinessRegistrationStatus.SUBMITTED).Max(h => (DateTimeOffset?)h.ChangedAt) ?? x.SubmittedAt
        });
        if (submittedBefore is not null)
            waiting = waiting.Where(x => x.registration.Status == BusinessRegistrationStatus.SUBMITTED && x.last < submittedBefore);
        var total = await waiting.CountAsync(ct);
        var items = await (
            from row in waiting
            join company in db.Companies.AsNoTracking()on row.registration.CompanyId equals company.CompanyId
            orderby row.registration.Status == BusinessRegistrationStatus.SUBMITTED ? 0 : 1, row.registration.Status == BusinessRegistrationStatus.SUBMITTED ? row.last : null, row.registration.CreatedAt descending, row.registration.RegistrationId
            select new RegistrationItem(row.registration.RegistrationId, row.registration.CompanyId, company.LegalName, company.DisplayName, company.TaxId, row.registration.Status, row.registration.SubmittedAt, row.registration.CreatedAt, row.last)).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }

    public Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct)
    {
        var index = CompanyPersonalData.Index(taxId);
        return db.Companies.AnyAsync(c => EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == index && c.TaxIdReserved && (exceptCompanyId == null || c.CompanyId != exceptCompanyId), ct);
    }

    public async Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query =
            from r in db.BusinessRegistrations.AsNoTracking()join c in db.Companies.AsNoTracking()on r.CompanyId equals c.CompanyId
            where r.ApplicantAccountId == applicantAccountId
            select new
            {
                r,
                c
            };
        if (status is not null)
            query = query.Where(x => x.r.Status == status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.r.CreatedAt).ThenBy(x => x.r.RegistrationId).Skip((page - 1) * pageSize).Take(pageSize).Select(x => new MyRegistrationItem(x.r.RegistrationId, x.r.CompanyId, x.r.Status, x.c.TaxId, x.c.LegalName, x.c.DisplayName, x.r.DecisionReason, x.r.SubmittedAt, x.r.ReviewedAt, x.r.CreatedAt, x.r.UpdatedAt, x.r.Version)).ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }

}
