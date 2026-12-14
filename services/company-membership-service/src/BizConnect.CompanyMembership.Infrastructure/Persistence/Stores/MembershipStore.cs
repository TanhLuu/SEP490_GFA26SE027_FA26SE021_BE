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

    public async Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        if (tenantId is { } scoped)
            return await scope.InTenant(scoped, () => InvitationsCoreAsync(tenantId, companyId, status, page, pageSize, now, ct));
        if (!scope.Unscoped || scope.Owner is not null)
            return await scope.InOwner(() => InvitationsCoreAsync(tenantId, companyId, status, page, pageSize, now, ct));
        // One company's invitations from every association, merged in the listing order before paging.
        var items = new List<MembershipInvitation>();
        var total = 0;
        foreach (var tenant in await scope.TenantsAsync(ct))
            using (TenantData.ForTenant(tenant))
            {
                var part = await InvitationsCoreAsync(tenantId, companyId, status, 1, page * pageSize, now, ct);
                items.AddRange(part.Items);
                total += part.Total;
            }

        return new(items.OrderByDescending(x => x.CreatedAt).ThenBy(x => CompanyStore.Key(x.InvitationId), StringComparer.Ordinal).Skip((page - 1) * pageSize).Take(pageSize).ToArray(), page, pageSize, total);
    }

    private async Task<MembershipPage<MembershipInvitation>> InvitationsCoreAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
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
        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.InvitationId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }


    public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => scope.InTenant(tenantId, () => PackagesCoreAsync(tenantId, status, page, pageSize, ct));
    private async Task<MembershipPage<MembershipPackage>> PackagesCoreAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenantId);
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
            var taxIndex = CompanyPersonalData.Index(search.Trim());
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId && (EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || c.LegalName.Contains(search) || c.DisplayName.Contains(search))));
        }

        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
}
