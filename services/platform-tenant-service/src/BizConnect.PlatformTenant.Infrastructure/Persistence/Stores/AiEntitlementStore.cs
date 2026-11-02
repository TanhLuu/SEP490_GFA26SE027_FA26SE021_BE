using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using MediatR;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class AiEntitlementStore(PlatformTenantDbContext db) : IAiEntitlementStore
{
    public const string SequenceName = "platform_ai_entitlement_revision_seq";
    public static long LockKey(Guid tenant) => System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes("PLATFORM_AI_ENTITLEMENT:" + tenant.ToString("D"))));
    public async Task<IReadOnlyList<Guid>> PageAsync(Guid? afterTenant, int size, CancellationToken ct)
    {
        var rows = afterTenant.HasValue ? db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id > {afterTenant.Value} ORDER BY tenant_id LIMIT {size}") : db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants ORDER BY tenant_id LIMIT {size}");
        return await rows.AsNoTracking().OrderBy(t => t.TenantId).Select(t => t.TenantId).ToArrayAsync(ct);
    }

    public async Task<T> InLockAsync<T>(Guid tenant, Func<Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        // READ COMMITTED: do not take a repeatable-read snapshot BEFORE waiting
        // for this lock. Clock and authoritative reads happen AFTER serialization.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey(tenant)})", ct);
        var result = await work();
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<Tenant[]> LockedTenantAsync(Guid id, CancellationToken ct) => db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {id} FOR UPDATE").AsNoTracking().ToArrayAsync(ct);
    public Task<TenantSubscription[]> LockedTermsAsync(Guid id, CancellationToken ct) => db.TenantSubscriptions.FromSqlInterpolated($"SELECT * FROM tenant_subscriptions WHERE tenant_id = {id} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
    public async Task FenceDefinitionsAsync(Guid id, string capability, CancellationToken ct)
    {
        // Existing writers serialize creation/lifecycle/preferences on the tenant.
        // SHARE locks fence independent expiry/metadata updates during the resolver without changing any business version.
        await db.FeatureDefinitions.FromSqlInterpolated($"SELECT * FROM feature_definitions WHERE code = {capability} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
        await db.TenantSettings.FromSqlInterpolated($"SELECT * FROM tenant_settings WHERE tenant_id = {id} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
    }

    public Task<PlanVersion[]> LockedVersionsAsync(Guid id, CancellationToken ct) => db.PlanVersions.FromSqlInterpolated($"SELECT * FROM plan_versions WHERE plan_version_id = {id} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
    public Task<PlanVersionQuota[]> QuotasAsync(Guid id, CancellationToken ct) => db.PlanVersionQuotas.AsNoTracking().Include(q => q.Quota).Where(q => q.PlanVersionId == id).ToArrayAsync(ct);
    public Task<long> NextRevisionAsync(CancellationToken ct) => db.Database.SqlQueryRaw<long>("SELECT nextval('platform_ai_entitlement_revision_seq') AS \"Value\"").SingleAsync(ct);
}
