using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Infrastructure.External;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;

/// <summary>Runs in the request's association scope held by <see cref="CompanyStore"/>.</summary>
public sealed class MembershipStore(CompanyMembershipDbContext db, CompanyStore scope) : IMembershipStore
{
    public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => scope.InTenant(tenantId, async () =>
    {
        var row = await db.Memberships.FromSqlInterpolated($"SELECT * FROM \"Membership\" WHERE membership_id = {id} AND tenant_id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(ct);
        // Provisioning may have read the row before the HTTP call in this same request scope.
        // Refresh tracked values under the row lock rather than using stale identity-map data.
        if (row is not null)
            await db.Entry(row).ReloadAsync(ct);
        return row;
    });
    public async Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct)
    {
        if (!await scope.LocateAsync<MembershipPackageSubscription>(x => x.SubscriptionId == id, ct))
            return null;
        return await scope.InOwner(async () =>
        {
            var row = await db.MembershipPackageSubscriptions.FromSqlInterpolated($"SELECT * FROM \"MembershipPackageSubscription\" WHERE subscription_id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
            if (row is not null)
                await db.Entry(row).ReloadAsync(ct);
            return row;
        });
    }

    public async Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct)
    {
        if (tenantId is { } scoped)
            return await scope.InTenant(scoped, () => LockInvitationCoreAsync(id, tenantId, companyId, ct));
        if (!await scope.LocateAsync<MembershipInvitation>(x => x.InvitationId == id, ct))
            return null;
        return await scope.InOwner(() => LockInvitationCoreAsync(id, tenantId, companyId, ct));
    }

    private Task<MembershipInvitation?> LockInvitationCoreAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct)
    {
        // Invitations have no version column. Lock the scoped row inside the existing transaction
        // for ALL mutations so accept/cancel/decline cannot overwrite each other's terminal states.
        var query = tenantId is { } tenant ? db.MembershipInvitations.FromSqlInterpolated($"SELECT * FROM \"MembershipInvitation\" WHERE invitation_id = {id} AND tenant_id = {tenant} FOR UPDATE") : companyId is { } company ? db.MembershipInvitations.FromSqlInterpolated($"SELECT * FROM \"MembershipInvitation\" WHERE invitation_id = {id} AND company_id = {company} FOR UPDATE") : throw new InvalidOperationException("Invitation mutation requires an authorized scope.");
        return query.SingleOrDefaultAsync(ct);
    }

    public async Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct, string? search = null)
    {
        if (tenantId is { } scoped)
            return await scope.InTenant(scoped, () => InvitationsCoreAsync(tenantId, companyId, status, page, pageSize, now, ct, search));
        if (!scope.Unscoped || scope.Owner is not null)
            return await scope.InOwner(() => InvitationsCoreAsync(tenantId, companyId, status, page, pageSize, now, ct, search));
        // One company's invitations from every association, merged in the listing order before paging.
        var items = new List<MembershipInvitation>();
        var total = 0;
        foreach (var tenant in companyId is { } one ? await scope.TenantsAsync([one], ct) : await scope.TenantsAsync(ct))
            using (TenantData.ForTenant(tenant))
            {
                var part = await InvitationsCoreAsync(tenantId, companyId, status, 1, page * pageSize, now, ct, search);
                items.AddRange(part.Items);
                total += part.Total;
            }

        return new(items.OrderByDescending(x => x.CreatedAt).ThenBy(x => CompanyStore.Key(x.InvitationId), StringComparer.Ordinal).Skip((page - 1) * pageSize).Take(pageSize).ToArray(), page, pageSize, total);
    }

    private async Task<MembershipPage<MembershipInvitation>> InvitationsCoreAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct, string? search)
    {
        var query = db.MembershipInvitations.AsNoTracking().AsQueryable();
        if (tenantId is not null)
            query = query.Where(x => x.TenantId == tenantId);
        if (companyId is not null)
            query = query.Where(x => x.CompanyId == companyId);
        if (tenantId is null && companyId is null)
            throw new InvalidOperationException("Invitation listing requires an authorized scope.");
        if (status == MembershipInvitationStatus.EXPIRED)
            query = query.Where(x => x.Status == MembershipInvitationStatus.EXPIRED || x.Status == MembershipInvitationStatus.PENDING && x.ExpiresAt <= now);
        else if (status == MembershipInvitationStatus.PENDING)
            query = query.Where(x => x.Status == MembershipInvitationStatus.PENDING && x.ExpiresAt > now);
        else if (status is not null)
            query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var named = CompaniesNamed(search);
            query = query.Where(x => named.Contains(x.CompanyId));
        }

        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.InvitationId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }


    // PostgreSQL translate also removes decomposed Vietnamese tone marks (extra source characters).
    private const string Accents = "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÈÉẺẼẸÊỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÙÚỦŨỤƯỪỨỬỮỰỲÝỶỸỴĐ\u0300\u0301\u0303\u0309\u0323\u0302\u0306\u031B";
    private const string Plain = "aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyydaaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd";
    /// <summary>Companies whose display or legal name contains the text, ignoring letter case and tone marks.</summary>
    private IQueryable<Guid> CompaniesNamed(string search)
    {
        var term = SearchText.Fold(search);
        return db.Companies.Where(c => CompanyMembershipDbContext.Translate(c.DisplayName, Accents, Plain).ToLower().Contains(term) ||
            CompanyMembershipDbContext.Translate(c.LegalName, Accents, Plain).ToLower().Contains(term)).Select(c => c.CompanyId);
    }

    public Task<MembershipPage<Membership>> MembersAsync(Guid tenantId, MembershipStatus? status, DateTimeOffset? endsBefore,
        string? search, int page, int size, CancellationToken ct) => scope.InTenant(tenantId, async () =>
    {
        var query = db.Memberships.AsNoTracking().Where(m => m.TenantId == tenantId);
        if (status.HasValue) query = query.Where(m => m.Status == status);
        if (endsBefore.HasValue) query = query.Where(m => m.EndsAt <= endsBefore);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var named = CompaniesNamed(search);
            query = query.Where(m => named.Contains(m.CompanyId));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(m => m.CreatedAt).ThenBy(m => m.MembershipId).Skip((page - 1) * size).Take(size).ToArrayAsync(ct);
        return new MembershipPage<Membership>(items, page, size, total);
    });

    public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct, string? search = null, string? billingCycle = null) => scope.InTenant(tenantId, () => PackagesCoreAsync(tenantId, status, page, pageSize, ct, search, billingCycle));
    private async Task<MembershipPage<MembershipPackage>> PackagesCoreAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct, string? search = null, string? billingCycle = null)
    {
        var query = db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (billingCycle != null) query = query.Where(x => x.BillingCycle == billingCycle);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = SearchText.Fold(search);
            query = query.Where(x => CompanyMembershipDbContext.Translate(x.Name, Accents, Plain).ToLower().Contains(term) ||
                x.Code.ToLower().Contains(term));
        }
        if (status is not null)
            query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(ct);
        return new(await query.OrderBy(x => x.Code).ThenBy(x => x.PackageId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }

    public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, DateTimeOffset now, CancellationToken ct) => scope.InTenant(tenantId, () => ApplicationsCoreAsync(tenantId, status, search, page, pageSize, now, ct));
    private async Task<MembershipPage<MembershipApplication>> ApplicationsCoreAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        var query = db.MembershipApplications.AsNoTracking().Where(x => x.TenantId == tenantId);
        // A waiting request past its review deadline reads as EXPIRED.
        if (status == MembershipApplicationStatus.SUBMITTED)
            query = query.Where(x => x.Status == MembershipApplicationStatus.SUBMITTED && (x.ExpiresAt == null || x.ExpiresAt > now));
        else if (status == MembershipApplicationStatus.EXPIRED)
            query = query.Where(x => x.Status == MembershipApplicationStatus.EXPIRED || x.Status == MembershipApplicationStatus.SUBMITTED && x.ExpiresAt <= now);
        else if (status is not null)
            query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var taxIndex = CompanyPersonalData.SearchIndex(search);
            var named = CompaniesNamed(search);
            query = query.Where(x => named.Contains(x.CompanyId) || db.Companies.Any(c => c.CompanyId == x.CompanyId && EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex));
        }

        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
}
