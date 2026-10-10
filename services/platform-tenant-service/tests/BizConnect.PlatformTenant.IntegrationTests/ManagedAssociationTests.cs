using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class ManagedAssociationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2027-08-01T00:00:00Z");
    private static AssociationRegistration Draft(Guid owner) => AssociationRegistration.CreateDraft(owner,
        "Managed association", null, "contact@example.test", null, null, "Administrator", "admin@example.test", null, Now);

    [Fact]
    public void Super_admin_establishment_preserves_assigned_owner_without_selecting_a_plan_or_activating_tenant()
    {
        var owner = Guid.NewGuid(); var admin = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var registration = Draft(owner);
        registration.EstablishBySuperAdmin(tenant, admin, Now);
        Assert.Equal(owner, registration.SubmittedByAccountId);
        Assert.Equal(admin, registration.ReviewedByAccountId);
        Assert.Equal(tenant, registration.ApprovedTenantId);
        Assert.Equal(AssociationRegistrationStatus.APPROVED, registration.Status);
        Assert.Null(registration.RequestedPlanVersionId);
        Assert.Equal(TenantStatus.PENDING, Tenant.CreatePending(tenant, "TEN-TEST", registration.LegalName, "UTC", "vi-VN", admin, Now).Status);
        Assert.Throws<DomainValidationException>(() => registration.Submit(owner, Now));
    }

    [Fact]
    public void Only_assigned_administrator_selects_one_initial_plan_and_payment_remains_pending()
    {
        var owner = Guid.NewGuid(); var tenant = Guid.NewGuid(); var plan = Guid.NewGuid();
        var registration = Draft(owner);
        Assert.Throws<DomainValidationException>(() => registration.SelectInitialPlan(plan, owner, Now));
        registration.EstablishBySuperAdmin(tenant, Guid.NewGuid(), Now);
        Assert.Throws<DomainValidationException>(() => registration.SelectInitialPlan(plan, Guid.NewGuid(), Now));
        Assert.Null(registration.RequestedPlanVersionId);
        registration.SelectInitialPlan(plan, owner, Now);
        Assert.Equal(plan, registration.RequestedPlanVersionId);
        Assert.Throws<DomainValidationException>(() => registration.SelectInitialPlan(Guid.NewGuid(), owner, Now));
        var subscription = TenantSubscription.CreateInitial(tenant, plan, BillingPeriod.MONTHLY, Now);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, subscription.Status);
        Assert.Null(subscription.BillingInvoiceId);
    }

    [Fact]
    public async Task Public_self_registration_and_managed_tenant_creation_require_super_admin()
    {
        // TestServer authorization and validation only; no persistence, IAM network or email delivery.
        await using var factory = new PlatformTenantWebApplicationFactory();
        using var anonymous = factory.CreateClient();
        using var ordinary = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        foreach (var route in new[] { "/api/association-registrations", "/api/admin/tenants" })
        {
            using var unauthenticated = await anonymous.PostAsJsonAsync(route, new { });
            using var forbidden = await ordinary.PostAsJsonAsync(route, new { });
            Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
        using var blockedSubmit = await ordinary.PostAsync($"/api/association-registrations/{Guid.NewGuid()}/submit", null);
        Assert.Equal(HttpStatusCode.Forbidden, blockedSubmit.StatusCode);
        using var invalid = await admin.PostAsJsonAsync("/api/admin/tenants", new { clientRequestId = Guid.Empty });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }
}
