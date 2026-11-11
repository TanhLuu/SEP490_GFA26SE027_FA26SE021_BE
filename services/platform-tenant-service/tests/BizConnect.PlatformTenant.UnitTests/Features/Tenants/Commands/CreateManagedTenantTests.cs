using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.Tenants.Commands.CreateManagedTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Commands;

// FN-012-01 Create association and appoint AA
public sealed class CreateManagedTenantTests
{
    private readonly FakeOnboardingStore _store = new() { Tenant = null, Registration = null };
    private readonly FakeAdministratorProvisioning _iam = new();
    private readonly TestAccount _actor = new();
    private CreateManagedTenantRequest Request(string name = "Hoa Binh Association") => new() { ClientRequestId = TestData.TenantId, LegalName = name, ShortName = "HBBA", ContactEmail = "office@example.com", ContactPhone = "0901234567", AddressText = "Hoa Binh", AdministratorName = "An Nguyen", AdministratorEmail = "admin@example.com" };

    private Task<ManagedTenantCreated> Create(CreateManagedTenantRequest? request = null) =>
        new CreateManagedTenantCommandHandler(_store, _iam, _actor, new TestClock()).Handle(new(request ?? Request()), default);

    [Fact, UnitCase("FN-012-01", "UTCID01", "N", Pre = "Super Admin creates a new association", Input = "Complete association and administrator details; then replay the same request",
        Return = "Pending tenant, registration, profile and one access event; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN012_01_UTCID01_CreatesOnePendingTenantAcrossReplay()
    {
        var result = await Create();

        Assert.Equal(TestData.TenantId, result.TenantId);
        Assert.Equal(TenantStatus.PENDING, _store.Tenant!.Status);
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessPreparationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
        Assert.Equal(result, await Create());
        Assert.Single(_iam.Accounts);
        Assert.Single(_store.Added.OfType<Tenant>());
        Assert.Single(_store.Added.OfType<OutboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-012-01", "UTCID02", "A", Pre = "Request id already belongs to another payload", Input = "Same id; different legal name",
        Return = "No second IAM call or save", Exception = "ConflictException")]
    public async Task FN012_01_UTCID02_RejectsReusedIdentityWithChangedDetails()
    {
        await Create();

        await Assert.ThrowsAsync<ConflictException>(() => Create(Request("Different association")));
        Assert.Single(_iam.Calls);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-012-01", "UTCID03", "A", Pre = "Caller is not Super Admin", Input = "Create association",
        Return = "Nothing provisioned or stored", Exception = "ForbiddenException")]
    public async Task FN012_01_UTCID03_RejectsNonAdministratorBeforeProvisioning()
    {
        _actor.IsSuperAdmin = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Create());
        Assert.Empty(_iam.Calls);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-012-01", "UTCID04", "A", Pre = "IAM is unavailable", Input = "Valid creation request",
        Return = "No partial association", Exception = "HttpRequestException")]
    public async Task FN012_01_UTCID04_ProvisioningFailureStoresNothing()
    {
        _iam.Failure = new HttpRequestException("IAM offline");

        await Assert.ThrowsAsync<HttpRequestException>(() => Create());
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-012-01", "UTCID05", "A", Pre = "Super Admin creates a new association", Input = "Administrator email 'admin at example'",
        Return = "No IAM account, tenant or save", Exception = "ApplicationValidationException (valid email required)")]
    public async Task FN012_01_UTCID05_InvalidAdministratorEmailIsRejected()
    {
        var request = new CreateManagedTenantRequest { ClientRequestId = TestData.TenantId, LegalName = "Hoa Binh Association", ShortName = "HBBA", ContactEmail = "office@example.com", ContactPhone = "0901234567", AddressText = "Hoa Binh", AdministratorName = "An Nguyen", AdministratorEmail = "admin at example" };

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(request));
        Assert.Empty(_iam.Calls);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-012-01", "UTCID06", "A", Pre = "Super Admin creates a new association", Input = "Request without ClientRequestId (empty GUID)",
        Return = "No IAM account, tenant or save", Exception = "ApplicationValidationException (ClientRequestId is required)")]
    public async Task FN012_01_UTCID06_RequestIdentityIsRequired()
    {
        var request = new CreateManagedTenantRequest { ClientRequestId = Guid.Empty, LegalName = "Hoa Binh Association", ShortName = "HBBA", ContactEmail = "office@example.com", ContactPhone = "0901234567", AddressText = "Hoa Binh", AdministratorName = "An Nguyen", AdministratorEmail = "admin@example.com" };

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(request));
        Assert.Empty(_iam.Calls);
        Assert.Equal(0, _store.Saves);
    }
}
