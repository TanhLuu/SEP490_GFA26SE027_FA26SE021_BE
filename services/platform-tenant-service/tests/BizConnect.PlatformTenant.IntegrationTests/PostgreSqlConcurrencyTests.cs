using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Trait("Category", "PostgreSql")]
[Collection("PostgreSql verification")]
public sealed class PostgreSqlConcurrencyTests
{
    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task Initial_plan_selection_concurrent_requests_create_one_subscription_and_invoice_request()
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var now = new DateTimeOffset(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtcNow(now);
        var owner = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        Guid registrationId;
        Guid versionId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            Assert.True(db.Database.IsNpgsql());
            var plan = PlatformPlan.Create("PG_" + Guid.NewGuid().ToString("N"), "Plan", null, CatalogStatus.ACTIVE, now);
            var version = PlanVersion.Create(plan.PlanId, 1, 10000m, BillingPeriod.MONTHLY, now.AddDays(-1), null, now, [], []);
            var registration = AssociationRegistration.CreatePendingAssignment(owner, "Association", null, "contact@example.test", null, null, "Admin", "admin@example.test", null, now);
            registration.EstablishBySuperAdmin(tenantId, Guid.NewGuid(), now);
            db.AddRange(plan, version, registration, Tenant.CreatePending(tenantId, "TEN-" + tenantId.ToString("N"), "Association", Guid.NewGuid(), now));
            await db.SaveChangesAsync();
            registrationId = registration.AssociationRegistrationId;
            versionId = version.PlanVersionId;
        }
        gate.Arm();
        using var client = factory.CreateAuthenticatedClient(accountId: owner);
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync($"/api/association-registrations/{registrationId}/select-plan", new { planVersionId = versionId })));
        var ids = new List<Guid>();
        foreach (var response in results)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var body = await response.Content.ReadFromJsonAsync<Selection>();
                ids.Add(body!.SubscriptionId);
            }
        }
        Assert.Equal(ids[0], ids[1]);
        gate.AssertExecuted();
        await using var check = factory.Services.CreateAsyncScope();
        var saved = check.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var subscription = Assert.Single(await saved.TenantSubscriptions.ToArrayAsync());
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, subscription.Status);
        Assert.Equal(1, await saved.OutboxMessages.CountAsync(m => m.EventType == SubscriptionInvoiceRequest.EventType));
        Assert.Equal(TenantStatus.PENDING, (await saved.Tenants.SingleAsync()).Status);
    }

    private sealed record Selection(Guid SubscriptionId);
    private sealed class LockGate : DbCommandInterceptor
    {
        private bool _armed;
        private int _arrivals;
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ConcurrentBag<string> _executed = [];
        public void Arm() => _armed = true;
        private bool Matches(DbCommand command) => _armed && command.CommandText.Contains("FROM association_registrations", StringComparison.OrdinalIgnoreCase) && command.CommandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Matches(command) && Interlocked.Increment(ref _arrivals) <= 2)
            {
                if (Volatile.Read(ref _arrivals) == 2) _ready.TrySetResult();
                await _ready.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Matches(command)) _executed.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public void AssertExecuted() => Assert.True(_executed.Count >= 2, "Both PostgreSQL row locks must execute.");
    }
}
