using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.Support;
public sealed class SupportAndOnboardingTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task StaffWithSupportPermissions_CanReplyAndResolve()
    {
        var tenant = await SeedTenantAsync(); var request = await SeedSupportAsync(tenant);
        Authenticate(tenant.TenantId, false, "TENANT_SUPPORT_READ", "TENANT_SUPPORT_CREATE");
        var route = $"/api/tenants/{tenant.TenantId}/support-inbox/{request.SupportRequestId}";
        using var reply = await Client.PostAsJsonAsync(route + "/messages", new SupportReplyInput(Guid.NewGuid(), request.Version, "Response"));
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        using var scope = Factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var saved = await db.SupportRequests.AsNoTracking().SingleAsync();
        using var resolve = await Client.PostAsJsonAsync(route + "/resolve", new SupportReplyInput(Guid.NewGuid(), saved.Version, "Resolved"));
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        Assert.Equal(SupportRequestStatus.RESOLVED, (await db.SupportRequests.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(2, await db.SupportMessages.CountAsync());
    }
    [Fact]
    public async Task SupportList_TellsWhoRepliedLast_IgnoringSystemLines()
    {
        var tenant = await SeedTenantAsync();
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var request = new SupportRequest { SupportRequestId = Guid.NewGuid(), TenantId = tenant.TenantId, RequesterAccountId = Guid.NewGuid(),
                Subject = "AA asks", Description = "Help", Status = SupportRequestStatus.IN_PROGRESS, CreatedAt = at };
            var silent = new SupportRequest { SupportRequestId = Guid.NewGuid(), TenantId = tenant.TenantId, RequesterAccountId = Guid.NewGuid(),
                Subject = "No reply yet", Description = "Help", Status = SupportRequestStatus.OPEN, CreatedAt = at.AddMinutes(-5) };
            db.SupportRequests.AddRange(request, silent);
            db.SupportMessages.AddRange(
                new SupportMessage { MessageId = Guid.NewGuid(), SupportRequestId = request.SupportRequestId, AuthorRole = SupportAuthorRole.AA, Body = "More details", CreatedAt = at.AddMinutes(1) },
                new SupportMessage { MessageId = Guid.NewGuid(), SupportRequestId = request.SupportRequestId, AuthorRole = SupportAuthorRole.SA, Body = "Answer", CreatedAt = at.AddMinutes(2) },
                new SupportMessage { MessageId = Guid.NewGuid(), SupportRequestId = request.SupportRequestId, AuthorRole = SupportAuthorRole.SYSTEM, Kind = SupportMessageKind.REPLY, Body = "Status changed", CreatedAt = at.AddMinutes(3) });
            await db.SaveChangesAsync();
        }
        Authenticate(superAdmin: true);
        using var response = await Client.GetAsync("/api/admin/support-requests/page?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = body.RootElement.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal("SA", items[0].GetProperty("lastAuthorRole").GetString());
        Assert.Equal(at.AddMinutes(2).ToUnixTimeSeconds(), items[0].GetProperty("lastMessageAt").GetDateTimeOffset().ToUnixTimeSeconds());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("lastAuthorRole").ValueKind);
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("lastMessageAt").ValueKind);
    }
    [Fact]
    public async Task StaffWithoutSupportRead_CannotReply()
    {
        var tenant = await SeedTenantAsync(); var request = await SeedSupportAsync(tenant); Authenticate(tenant.TenantId);
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant.TenantId}/support-inbox/{request.SupportRequestId}/messages",
            new SupportReplyInput(Guid.NewGuid(), request.Version, "Unauthorized"));
        await AssertErrorAsync(response, HttpStatusCode.Forbidden);
        using var scope = Factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Empty(await db.SupportMessages.ToListAsync()); Assert.Equal(request.Version, (await db.SupportRequests.SingleAsync()).Version);
    }
    [Fact]
    public async Task SupportReadAlone_DoesNotGrantReplyPermission()
    {
        var tenant = await SeedTenantAsync(); var request = await SeedSupportAsync(tenant); Authenticate(tenant.TenantId, false, "TENANT_SUPPORT_READ");
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant.TenantId}/support-inbox/{request.SupportRequestId}/messages",
            new SupportReplyInput(Guid.NewGuid(), request.Version, "Unauthorized"));
        await AssertErrorAsync(response, HttpStatusCode.Forbidden);
    }
    [Fact]
    public async Task SuperAdmin_CannotUseAssociationSupportApi()
    {
        var tenant = await SeedTenantAsync(); var request = await SeedSupportAsync(tenant); Authenticate(superAdmin: true);
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant.TenantId}/support-inbox/{request.SupportRequestId}/resolve",
            new SupportReplyInput(Guid.NewGuid(), request.Version, "Unauthorized"));
        await AssertErrorAsync(response, HttpStatusCode.Forbidden);
    }
    [Fact, Trait("Flow", "MF01")]
    public async Task DuplicateSubdomain_IsRejectedWithoutChange()
    {
        await SeedTenantAsync(subdomain: "existing"); var tenant = await SeedTenantAsync(); Authenticate(superAdmin: true);
        using var response = await Client.PutAsJsonAsync($"/api/admin/tenants/{tenant.TenantId}/site", new SetTenantSubdomainRequest("existing", tenant.Version));
        await AssertErrorAsync(response, HttpStatusCode.Conflict);
        using var scope = Factory.Services.CreateScope();
        Assert.Null((await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().Tenants.SingleAsync(x => x.TenantId == tenant.TenantId)).Subdomain);
    }
    [Fact, Trait("Flow", "MF01")]
    public async Task ReservedSubdomain_IsRejected()
    {
        var tenant = await SeedTenantAsync(); Authenticate(superAdmin: true);
        using var response = await Client.PutAsJsonAsync($"/api/admin/tenants/{tenant.TenantId}/site", new SetTenantSubdomainRequest("admin", tenant.Version));
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
    }
    [Fact, Trait("Flow", "MF01")]
    public async Task InitialPlanWithoutApprovedLegalDossier_IsRejected()
    {
        var tenant = await SeedTenantAsync(TenantStatus.PENDING); Authenticate();
        using var scope = Factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var registration = new AssociationRegistration { AssociationRegistrationId = Guid.NewGuid(), ApprovedTenantId = tenant.TenantId,
            SubmittedByAccountId = Factory.Iam.AccountId, LegalName = "Integration", ContactEmail = "test@integration.test",
            RepresentativeEmail = "test@integration.test", RepresentativeName = "Test", Status = AssociationRegistrationStatus.ESTABLISHED,
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        db.AssociationRegistrations.Add(registration); await db.SaveChangesAsync();
        using var response = await Client.PostAsJsonAsync($"/api/association-registrations/{registration.AssociationRegistrationId}/select-plan", new { planVersionId = Guid.NewGuid() });
        await AssertErrorAsync(response, HttpStatusCode.Conflict, "LEGAL_VERIFICATION_REQUIRED");
        Assert.Empty(await db.TenantSubscriptions.ToListAsync());
    }
    [Theory, Trait("Flow", "MF01")]
    [InlineData("storage/ensure")]
    [InlineData("complete-provisioning")]
    public async Task UnpaidTenant_CannotProvisionStorageOrActivate(string action)
    {
        var tenant = await SeedTenantAsync(TenantStatus.PENDING);
        Authenticate(superAdmin: true);
        var storageCalls = Factory.Storage.Calls;

        using var response = await Client.PostAsync($"/api/admin/tenants/{tenant.TenantId}/{action}", null);

        await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(storageCalls, Factory.Storage.Calls);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var saved = await db.Tenants.AsNoTracking().SingleAsync(t => t.TenantId == tenant.TenantId);
        Assert.Equal(TenantStatus.PENDING, saved.Status);
        Assert.Null(saved.ProvisionedAt);
        Assert.Null(saved.ActivatedAt);
        Assert.Empty(await db.TenantSubscriptions.ToListAsync());
    }

    [Fact, Trait("Flow", "MF01")]
    public async Task VerifiedPayment_ProvisionsStorageBeforeActivatingTenant()
    {
        var tenant = await SeedTenantAsync(TenantStatus.PENDING); var now = DateTimeOffset.UtcNow; var invoiceId = Guid.NewGuid();
        using var scope = Factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var plan = new PlatformPlan { PlanId = Guid.NewGuid(), Code = "INTEGRATION", Name = "Test", Status = CatalogStatus.ACTIVE, CreatedAt = now };
        var version = new PlanVersion { PlanVersionId = Guid.NewGuid(), PlanId = plan.PlanId, VersionNo = 1, PriceAmount = 1000,
            BillingPeriod = BillingPeriod.MONTHLY, EffectiveFrom = now.AddDays(-1), CreatedAt = now };
        var subscription = new TenantSubscription { SubscriptionId = Guid.NewGuid(), TenantId = tenant.TenantId,
            PlanVersionId = version.PlanVersionId, Status = TenantSubscriptionStatus.PENDING_PAYMENT, Operation = SubscriptionOperation.INITIAL,
            BillingInvoiceId = invoiceId, StartsAt = now, EndsAt = now.AddMonths(1), CreatedAt = now, UpdatedAt = now };
        db.PlatformPlans.Add(plan); db.PlanVersions.Add(version); db.TenantSubscriptions.Add(subscription);
        db.AssociationRegistrations.Add(new AssociationRegistration { AssociationRegistrationId = Guid.NewGuid(), ApprovedTenantId = tenant.TenantId,
            SubmittedByAccountId = Factory.Iam.AccountId, LegalName = "Integration", ContactEmail = "test@integration.test",
            RepresentativeEmail = "test@integration.test", RepresentativeName = "Test", Status = AssociationRegistrationStatus.ESTABLISHED,
            CreatedAt = now, UpdatedAt = now });
        db.AssociationVerifications.Add(new AssociationVerification { VerificationId = Guid.NewGuid(), TenantId = tenant.TenantId,
            Kind = AssociationVerificationKind.INITIAL, Status = AssociationVerificationStatus.APPROVED, CreatedAt = now, UpdatedAt = now, DecidedAt = now });
        var prepared = AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessPreparationRequested, Factory.Iam.AccountId, tenant.TenantId, now);
        prepared.Status = OutboxMessageStatus.PUBLISHED; prepared.PublishedAt = now; db.OutboxMessages.Add(prepared);
        await db.SaveChangesAsync();
        var payment = new PlatformSubscriptionPaymentVerified(Guid.NewGuid(), invoiceId, tenant.TenantId, subscription.SubscriptionId, now, now, "INTEGRATION");
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        await mediator.Send(new ProcessVerifiedPaymentCommand(payment, JsonSerializer.Serialize(payment), now));
        Assert.Equal(TenantStatus.PROVISIONING, (await db.Tenants.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(0, Factory.Storage.Calls);
        await mediator.Send(new CompleteTenantProvisioningCommand(tenant.TenantId));
        Assert.Equal(1, Factory.Storage.Calls);
        Assert.Equal(TenantStatus.ACTIVE, (await db.Tenants.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, (await db.TenantSubscriptions.AsNoTracking().SingleAsync()).Status);
        Assert.Single(await db.OutboxMessages.Where(x => x.EventType == IntegrationEventTypes.AssociationAdminAccessActivationRequested).ToListAsync());
    }
}
