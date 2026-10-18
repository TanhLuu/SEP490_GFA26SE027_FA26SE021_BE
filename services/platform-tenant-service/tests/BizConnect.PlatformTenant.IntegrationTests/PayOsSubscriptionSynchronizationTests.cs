using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class PayOsSubscriptionSynchronizationTests
{
    [PostgreSqlTheory]
    [InlineData("VOID", 0, false, true, SubscriptionOperation.INITIAL)]
    [InlineData("VOID", 0, false, true, SubscriptionOperation.RENEW)]
    [InlineData("VOID", 0, false, true, SubscriptionOperation.CHANGE_PLAN)]
    [InlineData("PAID", 1000, false, false, SubscriptionOperation.INITIAL)]
    [InlineData("VOID", 1, false, false, SubscriptionOperation.INITIAL)]
    [InlineData("VOID", 0, true, false, SubscriptionOperation.INITIAL)]
    public async Task VerifiedBillingEvidenceCancelsOnlyAnUnpaidOwnedTerm(string status, decimal paid, bool wrongTenant, bool cancels, SubscriptionOperation operation)
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin);
        var tenant = approved.Tenant.TenantId; var subscription = approved.Subscription.SubscriptionId;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var term = await db.TenantSubscriptions.Include(t => t.PlanVersion).SingleAsync(t => t.SubscriptionId == subscription);
        var initialId = subscription;
        if (operation != SubscriptionOperation.INITIAL)
        {
            term.ConfirmVerifiedPayment(Guid.NewGuid(), factory.Clock.GetUtcNow());
            term.Activate(factory.Clock.GetUtcNow(), term.PlanVersion.BillingPeriod);
            var organization = await db.Tenants.SingleAsync(t => t.TenantId == tenant);
            organization.StartProvisioning(factory.Clock.GetUtcNow()); organization.Activate(factory.Clock.GetUtcNow());
            var next = TenantSubscription.CreateNext(tenant, term.PlanVersionId, term.PlanVersion.BillingPeriod,
                term.EndsAt, factory.Clock.GetUtcNow(), operation);
            db.TenantSubscriptions.Add(next); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            subscription = next.SubscriptionId;
            term = await db.TenantSubscriptions.Include(t => t.PlanVersion).SingleAsync(t => t.SubscriptionId == subscription);
        }
        var invoiceId = Guid.NewGuid();
        var payload = new { invoice = new { invoiceId, sourceType = "PLATFORM_SUBSCRIPTION", sourceId = subscription,
            tenantId = wrongTenant ? Guid.NewGuid() : tenant, payerType = "TENANT", payerId = tenant,
            payeeType = "PLATFORM", payeeId = (Guid?)null, totalAmount = term.PlanVersion.PriceAmount, paidAmount = paid, status } };
        using var rsa = RSA.Create(2048);
        var keyFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(keyFile, rsa.ExportRSAPrivateKeyPem());
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
                ["PlatformIntegration:BillingBaseUrl"] = "https://billing.invalid/",
                ["PlatformServiceCredentials:Issuer"] = "test-platform", ["PlatformServiceCredentials:KeyId"] = "test-key",
                ["PlatformServiceCredentials:PrivateKeyPath"] = keyFile,
            }).Build();
            using var http = new HttpClient(new Reply(payload));
            var synchronization = new SubscriptionInvoiceSynchronization(db, new PlatformMachineClient(http, config), factory.Clock);
            if (wrongTenant || status == "VOID" && paid > 0)
                await Assert.ThrowsAsync<ConflictException>(() => synchronization.SynchronizeAsync(tenant, subscription, invoiceId, default));
            else
            {
                await synchronization.SynchronizeAsync(tenant, subscription, invoiceId, default);
                await synchronization.SynchronizeAsync(tenant, subscription, invoiceId, default);
            }
            db.ChangeTracker.Clear();
            var updated = await db.TenantSubscriptions.SingleAsync(t => t.SubscriptionId == subscription);
            Assert.Equal(cancels ? TenantSubscriptionStatus.CANCELLED : TenantSubscriptionStatus.PENDING_PAYMENT, updated.Status);
            Assert.Null(updated.BillingInvoiceId);
            if (cancels && operation == SubscriptionOperation.INITIAL) {
                var registration = await db.AssociationRegistrations.SingleAsync(r => r.ApprovedTenantId == tenant);
                Assert.Null(registration.RequestedPlanVersionId);
                Assert.Equal(TenantStatus.PENDING, (await db.Tenants.SingleAsync(t => t.TenantId == tenant)).Status);
            }
            if (operation != SubscriptionOperation.INITIAL) {
                Assert.Equal(TenantSubscriptionStatus.ACTIVE, (await db.TenantSubscriptions.SingleAsync(t => t.SubscriptionId == initialId)).Status);
                Assert.Equal(TenantStatus.ACTIVE, (await db.Tenants.SingleAsync(t => t.TenantId == tenant)).Status);
            }
        }
        finally { File.Delete(keyFile); }
    }
    private sealed class Reply(object payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(payload) });
    }
}
