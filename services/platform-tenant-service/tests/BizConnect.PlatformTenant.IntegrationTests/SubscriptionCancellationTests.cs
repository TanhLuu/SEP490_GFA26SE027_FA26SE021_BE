using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SubscriptionCancellationTests
{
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
