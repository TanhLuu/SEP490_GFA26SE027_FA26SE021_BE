using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class PlatformOverviewTests
{
    [Fact]
    public async Task Overview_is_sa_only_and_does_not_query_database_for_other_roles()
    {
        await using var host = new PlatformTenantWebApplicationFactory();
        using var anonymous = host.CreateClient();
        using var business = host.CreateAuthenticatedClient(role: "BUSINESS_OWNER");
        using var association = host.CreateAuthenticatedClient(tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/platform/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync("/api/admin/platform/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await association.GetAsync("/api/admin/platform/overview")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task Overview_counts_associations_once_and_excludes_paid_contiguous_renewal_from_expiring()
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        var now = new DateTimeOffset(2035, 4, 1, 0, 0, 0, TimeSpan.Zero); host.Clock.SetUtcNow(now);
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var plan = PlatformPlan.Create("OVERVIEW_TEST", "Gói kiểm thử", null, CatalogStatus.ACTIVE, now);
            var version = PlanVersion.Create(plan.PlanId, 1, 1000, BillingPeriod.MONTHLY, now.AddYears(-1), null, now, [], []);
            db.AddRange(plan, version);
            Tenant Make(bool active, bool provisioning = false)
            {
                var tenant = Tenant.CreatePending(Guid.NewGuid(), "OV_" + Guid.NewGuid().ToString("N"), "Hiệp hội kiểm thử", Guid.NewGuid(), now);
                if (active || provisioning) tenant.StartProvisioning(now);
                if (active) tenant.Activate(now);
                db.Add(tenant); return tenant;
            }
            TenantSubscription Paid(Tenant tenant, DateTimeOffset start)
            {
                var term = TenantSubscription.CreateInitial(tenant.TenantId, version.PlanVersionId, BillingPeriod.MONTHLY, start);
                term.ConfirmVerifiedPayment(Guid.NewGuid(), start); term.Activate(start, BillingPeriod.MONTHLY); db.Add(term); return term;
            }
            var prepaid = Make(true); var current = Paid(prepaid, now.AddDays(-17));
            var next = TenantSubscription.CreateNext(prepaid.TenantId, version.PlanVersionId, BillingPeriod.MONTHLY,
                current.EndsAt, now, SubscriptionOperation.RENEW);
            next.ConfirmVerifiedPayment(Guid.NewGuid(), now); db.Add(next); // verified paid, effective date has not arrived
            Paid(Make(true), now.AddDays(-22));
            Paid(Make(true), now.AddMonths(-3)); // ended term is not an upcoming expiry
            Make(false, true); Make(false);
            await db.SaveChangesAsync();
        }
        var response = await sa.GetAsync("/api/admin/platform/overview");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await response.Content.ReadFromJsonAsync<PlatformOverview>();
        Assert.NotNull(data); Assert.Equal(5, data.TotalTenants); Assert.Equal(3, data.ActiveTenants);
        Assert.Equal(1, data.ExpiringWithin30Days); Assert.Equal(1, data.ProvisioningTenants);
        Assert.Equal(data.TotalTenants, data.StatusCounts.Sum(x => x.Count));
    }
}
