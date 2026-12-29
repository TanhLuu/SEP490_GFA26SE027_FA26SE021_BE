using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.Onboarding;

[Trait("Flow", "MF01")]
public sealed class AssociationOnboardingTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private const string TaxId = "0100109106";

    [Fact]
    public async Task SuperAdmin_CreatesOnePendingAssociation_EvenWhenTheRequestIsSentTwice()
    {
        var request = Request();
        var first = await CreateAsync(request);
        var second = await CreateAsync(request);

        Assert.Equal(first, second);
        Assert.Equal(request.ClientRequestId, first.TenantId);
        await InDatabaseAsync(async db =>
        {
            Assert.Equal((TenantStatus.PENDING, request.LegalName), await db.Tenants.Select(x => new ValueTuple<TenantStatus, string>(x.Status, x.LegalName)).SingleAsync());
            Assert.Equal(first.RegistrationId, (await db.AssociationRegistrations.SingleAsync()).AssociationRegistrationId);
            Assert.Single(await db.OutboxMessages.Where(x => x.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested).ToListAsync());
        });
    }

    [Fact]
    public async Task AssociationAdmin_CannotCreateAnAssociation()
    {
        Authenticate();
        using var response = await Client.PostAsJsonAsync("/api/admin/tenants", Request());
        await AssertErrorAsync(response, HttpStatusCode.Forbidden);
        await InDatabaseAsync(async db => Assert.Empty(await db.Tenants.ToListAsync()));
    }

    [Fact]
    public async Task ApprovedLegalDocuments_LetTheAssociationChooseItsFirstPlan()
    {
        var association = await CreateAsync(Request());
        var dossier = await SubmitAsync(association.RegistrationId, await UploadAsync(association.RegistrationId));

        Authenticate(superAdmin: true);
        using var approved = await Client.PostAsJsonAsync($"/api/admin/association-verifications/{dossier.Id}/approve", new { version = dossier.Version });
        Assert.True(approved.IsSuccessStatusCode, await approved.Content.ReadAsStringAsync());

        var plan = await SeedPlanAsync();
        Authenticate();
        using var chosen = await Client.PostAsJsonAsync($"/api/association-registrations/{association.RegistrationId}/select-plan", new SelectInitialPlanRequest(plan));
        Assert.True(chosen.IsSuccessStatusCode, await chosen.Content.ReadAsStringAsync());
        await InDatabaseAsync(async db =>
        {
            Assert.Equal(TaxId, (await db.Tenants.SingleAsync()).TaxId);
            Assert.Equal(AssociationVerificationStatus.APPROVED, (await db.AssociationVerifications.SingleAsync()).Status);
            Assert.Equal((TenantSubscriptionStatus.PENDING_PAYMENT, plan), await db.TenantSubscriptions
                .Select(x => new ValueTuple<TenantSubscriptionStatus, Guid>(x.Status, x.PlanVersionId)).SingleAsync());
            Assert.Single(await db.OutboxMessages.Where(x => x.EventType == SubscriptionInvoiceRequest.EventType).ToListAsync());
        });
    }

    [Fact]
    public async Task DocumentsSentBack_CanBeSubmittedAgain()
    {
        var association = await CreateAsync(Request());
        var dossier = await SubmitAsync(association.RegistrationId, await UploadAsync(association.RegistrationId));

        Authenticate(superAdmin: true);
        using var returned = await Client.PostAsJsonAsync($"/api/admin/association-verifications/{dossier.Id}/request-more-info",
            new { version = dossier.Version, reason = "Bản quét bị mờ, vui lòng gửi lại" });
        Assert.True(returned.IsSuccessStatusCode, await returned.Content.ReadAsStringAsync());

        var again = await SubmitAsync(association.RegistrationId, await UploadAsync(association.RegistrationId, Current(await returned.Content.ReadAsStringAsync())));
        Assert.Equal(dossier.Id, again.Id);
        await InDatabaseAsync(async db =>
        {
            Assert.Equal(AssociationVerificationStatus.SUBMITTED, (await db.AssociationVerifications.SingleAsync()).Status);
            Assert.Equal(TenantStatus.PENDING, (await db.Tenants.SingleAsync()).Status);
        });
    }

    private static CreateManagedTenantRequest Request() => new()
    {
        ClientRequestId = Guid.NewGuid(), LegalName = "Hiệp hội Doanh nghiệp Thử nghiệm", ShortName = "HHTN", ContactEmail = "contact@integration.test",
        ContactPhone = "0901234567", AddressText = "Thành phố Hồ Chí Minh", AdministratorEmail = "admin@integration.test", AdministratorName = "Trần Quản Trị"
    };

    private async Task<ManagedTenantCreated> CreateAsync(CreateManagedTenantRequest request)
    {
        Authenticate(superAdmin: true);
        using var response = await Client.PostAsJsonAsync("/api/admin/tenants", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ManagedTenantCreated>())!;
    }

    private async Task<(Guid Id, long Version)> UploadAsync(Guid registration, (Guid Id, long Version)? open = null)
    {
        Authenticate();
        var file = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.7 integration " + Guid.NewGuid()));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using var form = new MultipartFormDataContent { { new StringContent("ESTABLISHMENT"), "documentType" }, { file, "file", "quyet-dinh.pdf" } };
        if (open is { } dossier)
        {
            form.Add(new StringContent(dossier.Id.ToString()), "verificationId");
            form.Add(new StringContent(dossier.Version.ToString()), "version");
        }
        using var response = await Client.PostAsync($"/api/association-registrations/{registration}/legal-verification/documents", form);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return Current(await response.Content.ReadAsStringAsync());
    }

    private async Task<(Guid Id, long Version)> SubmitAsync(Guid registration, (Guid Id, long Version) dossier)
    {
        Authenticate();
        using var response = await Client.PostAsJsonAsync($"/api/association-registrations/{registration}/legal-verification/submit",
            new { verificationId = dossier.Id, version = dossier.Version, taxId = TaxId });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return Current(await response.Content.ReadAsStringAsync());
    }

    private static (Guid Id, long Version) Current(string view)
    {
        using var json = JsonDocument.Parse(view);
        var dossier = json.RootElement.GetProperty("current").GetProperty("verification");
        return (dossier.GetProperty("verificationId").GetGuid(), dossier.GetProperty("version").GetInt64());
    }

    private async Task<Guid> SeedPlanAsync()
    {
        var now = DateTimeOffset.UtcNow;
        var plan = new PlatformPlan { PlanId = Guid.NewGuid(), Code = "INTEGRATION", Name = "Gói thử nghiệm", Status = CatalogStatus.ACTIVE, CreatedAt = now };
        var version = new PlanVersion { PlanVersionId = Guid.NewGuid(), PlanId = plan.PlanId, VersionNo = 1, PriceAmount = 500_000,
            BillingPeriod = BillingPeriod.MONTHLY, EffectiveFrom = now.AddDays(-1), CreatedAt = now };
        await InDatabaseAsync(async db => { db.PlatformPlans.Add(plan); db.PlanVersions.Add(version); await db.SaveChangesAsync(); });
        return version.PlanVersionId;
    }

    private async Task InDatabaseAsync(Func<PlatformTenantDbContext, Task> action)
    {
        using var scope = Factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>());
    }
}
