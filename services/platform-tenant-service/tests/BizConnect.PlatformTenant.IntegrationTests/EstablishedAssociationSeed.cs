using System.IdentityModel.Tokens.Jwt;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.PlatformTenant.IntegrationTests;

internal sealed record EstablishedAssociation(Tenant Tenant, TenantSubscription Subscription, AssociationRegistration Registration);

internal static class EstablishedAssociationSeed
{
    // Test setup only: downstream lifecycle tests do not recreate the retired review workflow.
    internal static async Task<EstablishedAssociation> CreateAsync(
        PlatformTenantWebApplicationFactory factory, HttpClient owner, Guid versionId, string name)
    {
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(owner.DefaultRequestHeaders.Authorization!.Parameter);
        var accountId = Guid.Parse(jwt.Subject);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var now = factory.Clock.GetUtcNow();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var registration = AssociationRegistration.CreatePendingAssignment(accountId, name, null, "contact@example.test",
            null, null, "Administrator", "admin@example.test", null, now);
        registration.EstablishBySuperAdmin(tenantId, adminId, now);
        registration.SelectInitialPlan(versionId, accountId, now);
        var version = await db.PlanVersions.SingleAsync(v => v.PlanVersionId == versionId);
        var tenant = Tenant.CreatePending(tenantId, "TEN-" + tenantId.ToString("N"), name, adminId, now);
        var subscription = TenantSubscription.CreateInitial(tenantId, versionId, version.BillingPeriod, now);
        db.AddRange(registration, tenant, subscription,
            TenantProfile.CreateInitial(tenantId, name, null, "contact@example.test", null, null, now),
            SubscriptionInvoiceRequest.Create(subscription, version, now),
            AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessPreparationRequested, accountId, tenantId, now));
        await db.SaveChangesAsync();
        return new(tenant, subscription, registration);
    }
}
