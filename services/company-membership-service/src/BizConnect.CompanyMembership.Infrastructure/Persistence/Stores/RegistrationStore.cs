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
public sealed class RegistrationStore(CompanyMembershipDbContext db, CompanyStore scope) : IRegistrationStore
{
    public async Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.BusinessRegistrations.AsNoTracking().AsQueryable();
        if (status is not null)
            query = query.Where(x => x.Status == status);
        else
            query = query.Where(x => x.Status == BusinessRegistrationStatus.SUBMITTED || x.Status == BusinessRegistrationStatus.UNDER_REVIEW || x.Status == BusinessRegistrationStatus.NEED_MORE_INFO);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var taxIndex = CompanyPersonalData.Index(search.Trim());
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId && (EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || c.LegalName.Contains(search) || c.DisplayName.Contains(search))));
        }

        var total = await query.CountAsync(ct);
        var items = await (
            from registration in query
            join company in db.Companies.AsNoTracking()on registration.CompanyId equals company.CompanyId
            orderby registration.CreatedAt descending, registration.RegistrationId
            select new RegistrationItem(registration.RegistrationId, registration.CompanyId, company.LegalName, company.DisplayName, registration.Status, registration.SubmittedAt, registration.CreatedAt)).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }

    public Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct)
    {
        var index = CompanyPersonalData.Index(taxId);
        return db.Companies.AnyAsync(c => EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == index && (exceptCompanyId == null || c.CompanyId != exceptCompanyId), ct);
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
