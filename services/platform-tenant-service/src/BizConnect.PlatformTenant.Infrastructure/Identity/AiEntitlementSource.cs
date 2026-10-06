using System.Security.Cryptography;
using System.Text;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class AiEntitlementSource(PlatformTenantDbContext db, TimeProvider clock, IConfiguration config)
    : IAiEntitlementSource
{
    public const string SequenceName = "platform_ai_entitlement_revision_seq";

    public static long LockKey(Guid tenant) => System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(
        SHA256.HashData(Encoding.UTF8.GetBytes("PLATFORM_AI_ENTITLEMENT:" + tenant.ToString("D"))));

    public async Task<IReadOnlyList<Guid>> PageAsync(Guid? afterTenant, int size, CancellationToken ct)
    {
        if (size is < 1 or > 200) throw new ArgumentException("Invalid page size.");
        var rows = afterTenant.HasValue
            ? db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id > {afterTenant.Value} ORDER BY tenant_id LIMIT {size}")
            : db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants ORDER BY tenant_id LIMIT {size}");
        return await rows.AsNoTracking().OrderBy(t => t.TenantId).Select(t => t.TenantId).ToArrayAsync(ct);
    }

    public async Task<AiEntitlementSnapshot> EvaluateAsync(Guid tenantId, CancellationToken ct)
    {
        var lease = config.GetValue("AiEntitlement:ValiditySeconds", 120);
        if (lease is < 10 or > 3600) throw new InvalidOperationException("Invalid AI entitlement validity interval.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        // READ COMMITTED: do not take a repeatable-read snapshot BEFORE waiting
        // for this lock. Clock and authoritative reads happen AFTER serialization.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey(tenantId)})", ct);
        var tenants = await db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE")
            .AsNoTracking().ToArrayAsync(ct);
        if (tenants.Length == 0) throw new NotFoundException("Tenant was not found.");
        // Existing writers serialize creation/lifecycle/preferences on the tenant.
        // SHARE locks also fence independent expiry/metadata updates during the
        // multi-query existing resolver, without changing any business version.
        var subscriptions = await db.TenantSubscriptions.FromSqlInterpolated(
            $"SELECT * FROM tenant_subscriptions WHERE tenant_id = {tenantId} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
        var definitions = await db.FeatureDefinitions.FromSqlInterpolated(
            $"SELECT * FROM feature_definitions WHERE code = {AiEntitlementSync.FeatureCode} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
        var overrides = await db.TenantFeatureOverrides.FromSqlInterpolated(
            $"SELECT * FROM tenant_feature_overrides WHERE tenant_id = {tenantId} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
        await db.TenantSettings.FromSqlInterpolated(
            $"SELECT * FROM tenant_settings WHERE tenant_id = {tenantId} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
        var at = clock.GetUtcNow();
        var current = CurrentSubscriptionResolver.Resolve(subscriptions, at);
        var entitled = false;
        var until = at.AddSeconds(lease);
        if (current is not null)
        {
            var resolved = await new TenantOperationsRepository(db).GetEffectiveFeaturesAsync(tenantId, at, ct);
            entitled = resolved.Features.SingleOrDefault(f => f.Code == AiEntitlementSync.FeatureCode)?.OperationalEnabled == true;
            if (current.EndsAt is { } end && end < until) until = end;
            var versions = await db.PlanVersions.FromSqlInterpolated(
                $"SELECT * FROM plan_versions WHERE plan_version_id = {current.PlanVersionId} FOR SHARE").AsNoTracking().ToArrayAsync(ct);
            if (versions.Single().EffectiveTo is { } boundary && boundary > at && boundary < until) until = boundary;
        }
        var featureId = definitions.SingleOrDefault()?.FeatureId;
        foreach (var item in overrides.Where(o => o.FeatureId == featureId))
        {
            if (item.EffectiveFrom > at && item.EffectiveFrom < until) until = item.EffectiveFrom;
            if (item.EffectiveTo is { } end && end > at && end < until) until = end;
        }
        foreach (var term in subscriptions)
            if (term.StartsAt is { } start && start > at && start < until) until = start;
        var revision = await db.Database.SqlQueryRaw<long>(
            "SELECT nextval('platform_ai_entitlement_revision_seq') AS \"Value\"").SingleAsync(ct);
        var snapshot = new AiEntitlementSnapshot(tenantId, AiEntitlementSync.FeatureCode, entitled, at, until,
            current?.SubscriptionId, current?.PlanVersionId, revision, at);
        await tx.CommitAsync(ct);
        return snapshot;
    }
}
