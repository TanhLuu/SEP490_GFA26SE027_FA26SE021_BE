using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SubscriptionCancellationTests
{
    [PostgreSqlFact]
    public async Task Retiring_end_cancellation_preserves_history_and_unblocks_manual_renewal_and_change()
    {
        const string previous = "20261023130000_ReplaceAiTokenQuotasWithUsageAllowances";
        const string migration = "20261024110000_RemoveSubscriptionEndCancellation";
        using var database = new PostgreSqlTestDatabase(previous);
        var schema = new Npgsql.NpgsqlConnectionStringBuilder(database.ConnectionString).SearchPath;
        var options = new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(database.ConnectionString,
            provider => provider.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options;
        await using var db = new PlatformTenantDbContext(options);
        var now = new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero);
        var tenantId = Guid.NewGuid();
        var tenant = Tenant.CreatePending(tenantId, "RETIRE_CANCEL", "Association", Guid.NewGuid(), now);
        tenant.StartProvisioning(now); tenant.Activate(now);
        var plan = PlatformPlan.Create("RETIRE_CANCEL", "Manual purchases", null, CatalogStatus.ACTIVE, now);
        var version = PlanVersion.Create(plan.PlanId, 1, 2000, BillingPeriod.MONTHLY, now.AddYears(-1), null, now, [], []);
        var target = PlanVersion.Create(plan.PlanId, 2, 3000, BillingPeriod.MONTHLY, now, null, now, [], []);
        var current = TenantSubscription.CreateInitial(tenantId, version.PlanVersionId, BillingPeriod.MONTHLY, now);
        current.ConfirmVerifiedPayment(Guid.NewGuid(), now); current.Activate(now, BillingPeriod.MONTHLY);
        var historical = TenantSubscription.CreateInitial(tenantId, version.PlanVersionId, BillingPeriod.MONTHLY, now.AddMonths(-6));
        historical.ConfirmVerifiedPayment(Guid.NewGuid(), historical.StartsAt);
        historical.Activate(historical.StartsAt, BillingPeriod.MONTHLY);
        historical.EndForReplacement(historical.StartsAt.AddDays(5));
        db.AddRange(tenant, plan, version, target, current, historical);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE tenant_subscriptions SET cancel_at_period_end = TRUE WHERE subscription_id = {current.SubscriptionId}");
        db.ChangeTracker.Clear();
        var repository = new SubscriptionRepository(db, new Cancellation(), liveUsage: new TestLiveUsage());
        var renewal = await repository.CreateNextAsync(tenantId, target.PlanVersionId, SubscriptionOperation.RENEW, now, default);
        Assert.Equal(current.EndsAt, renewal.Subscription.StartsAt);
        await repository.CancelAsync(tenantId, renewal.Subscription.SubscriptionId, "Change selection", now, default);
        var change = await repository.CreateNextAsync(tenantId, target.PlanVersionId, SubscriptionOperation.CHANGE_PLAN, now, default, activateImmediately: true);
        Assert.True(change.Subscription.ActivatesImmediatelyOnPayment);
        Assert.Equal(current.SubscriptionId, (await repository.GetCurrentAsync(tenantId, now, default)).SubscriptionId);
        var before = await db.TenantSubscriptions.AsNoTracking().OrderBy(s => s.SubscriptionId)
            .Select(s => new { s.SubscriptionId, s.Status, s.StartsAt, s.EndsAt, s.CancelledAt, s.BillingInvoiceId }).ToArrayAsync();
        var migrator = db.GetService<IMigrator>();
        foreach (var stage in new[] { migration, previous, migration })
        {
            await migrator.MigrateAsync(stage);
            var columnExists = await db.Database.SqlQueryRaw<bool>("""
                SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = current_schema() AND table_name = 'tenant_subscriptions'
                    AND column_name = 'cancel_at_period_end') AS "Value"
                """).SingleAsync();
            Assert.Equal(stage == previous, columnExists);
            var after = await db.TenantSubscriptions.AsNoTracking().OrderBy(s => s.SubscriptionId)
                .Select(s => new { s.SubscriptionId, s.Status, s.StartsAt, s.EndsAt, s.CancelledAt, s.BillingInvoiceId }).ToArrayAsync();
            Assert.Equal(before, after);
        }
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [PostgreSqlFact]
    public async Task CancellationCommitsOnlyAfterBillingConfirmsAndLegacyCancellationCanBeRepaired()
    {
        using var database = new PostgreSqlTestDatabase();
        var options = new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(database.ConnectionString).Options;
        var now = DateTimeOffset.UtcNow;
        var tenantId = Guid.NewGuid();
        var plan = PlatformPlan.Create("CANCEL", "Cancellation plan", null, CatalogStatus.ACTIVE, now);
        var version = PlanVersion.Create(plan.PlanId, 1, 2000, BillingPeriod.MONTHLY, now, null, now, [], []);
        var term = TenantSubscription.CreateNext(tenantId, version.PlanVersionId, BillingPeriod.MONTHLY, now.AddMonths(1), now, SubscriptionOperation.RENEW);
        await using (var seed = new PlatformTenantDbContext(options))
        {
            seed.AddRange(Tenant.CreatePending(tenantId, "CANCEL", "Association", Guid.NewGuid(), now), plan, version, term,
                SubscriptionInvoiceRequest.Create(term, version, now));
            await seed.SaveChangesAsync();
        }
        var failed = new Cancellation { Failure = true };
        await using (var attempt = new PlatformTenantDbContext(options))
            await Assert.ThrowsAsync<ServiceUnavailableException>(() => new SubscriptionRepository(attempt, failed).CancelAsync(tenantId, term.SubscriptionId, "Stop renewal", now, default));
        await using (var check = new PlatformTenantDbContext(options))
            Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, (await check.TenantSubscriptions.SingleAsync()).Status);
        var confirmed = new Cancellation { BeforeConfirm = async () => {
            await using var check = new PlatformTenantDbContext(options);
            Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, (await check.TenantSubscriptions.SingleAsync()).Status);
        }};
        await using (var attempt = new PlatformTenantDbContext(options))
        {
            var result = await new SubscriptionRepository(attempt, confirmed).CancelAsync(tenantId, term.SubscriptionId, "Stop renewal", now, default);
            Assert.Equal(TenantSubscriptionStatus.CANCELLED, result.Status);
        }
        Assert.Equal(1, confirmed.Calls);
        // Same source is closed again on retry, including records cancelled by the old incomplete flow.
        var replay = new Cancellation();
        await using (var attempt = new PlatformTenantDbContext(options))
            await new SubscriptionRepository(attempt, replay).CancelAsync(tenantId, term.SubscriptionId, "Stop renewal", now, default);
        Assert.Equal(1, replay.Calls);
        Assert.Equal(confirmed.Source!.EventId, replay.Source!.EventId);
        Assert.Equal(confirmed.Source.OccurredAt, replay.Source.OccurredAt);
    }
    private sealed class Cancellation : ISubscriptionInvoiceCancellation
    {
        public bool Failure;
        public int Calls;
        public PlatformSubscriptionInvoiceRequested? Source;
        public Func<Task>? BeforeConfirm;
        public async Task CancelAsync(PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct)
        {
            Calls++; Source = source;
            if (BeforeConfirm is not null) await BeforeConfirm();
            if (Failure) throw new ServiceUnavailableException("Controlled Billing outage");
        }
    }
}
