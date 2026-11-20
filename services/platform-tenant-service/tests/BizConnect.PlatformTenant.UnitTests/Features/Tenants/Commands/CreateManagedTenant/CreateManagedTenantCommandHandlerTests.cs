using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.Tenants.Commands.CreateManagedTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Commands.CreateManagedTenant;

public sealed class CreateManagedTenantCommandHandlerTests
{
    private readonly FakeOnboardingStore _store = new() { Tenant = null, Registration = null };
    private readonly FakeAdministratorProvisioning _iam = new();
    private readonly TestAccount _actor = new();
    private CreateManagedTenantRequest Request(string name = "Hoa Binh Association") => new() { ClientRequestId = TestData.TenantId, LegalName = name, ShortName = "HBBA", ContactEmail = "office@example.com", ContactPhone = "0901234567", AddressText = "Hoa Binh", AdministratorName = "An Nguyen", AdministratorEmail = "admin@example.com" };

    private Task<ManagedTenantCreated> Create(CreateManagedTenantRequest? request = null) =>
        new CreateManagedTenantCommandHandler(_store, _iam, _actor, new TestClock()).Handle(new(request ?? Request()), default);

    [Fact]
    public async Task CreatesOnePendingTenantAcrossReplay()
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

    [Fact]
    public async Task RejectsReusedIdentityWithChangedDetails()
    {
        await Create();

        await Assert.ThrowsAsync<ConflictException>(() => Create(Request("Different association")));
        Assert.Single(_iam.Calls);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task RejectsNonAdministratorBeforeProvisioning()
    {
        _actor.IsSuperAdmin = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Create());
        Assert.Empty(_iam.Calls);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task ProvisioningFailureStoresNothing()
    {
        _iam.Failure = new HttpRequestException("IAM offline");

        await Assert.ThrowsAsync<HttpRequestException>(() => Create());
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task InvalidAdministratorEmailIsRejected()
    {
        var request = new CreateManagedTenantRequest { ClientRequestId = TestData.TenantId, LegalName = "Hoa Binh Association", ShortName = "HBBA", ContactEmail = "office@example.com", ContactPhone = "0901234567", AddressText = "Hoa Binh", AdministratorName = "An Nguyen", AdministratorEmail = "admin at example" };

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(request));
        Assert.Empty(_iam.Calls);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task RequestIdentityIsRequired()
    {
        var request = new CreateManagedTenantRequest { ClientRequestId = Guid.Empty, LegalName = "Hoa Binh Association", ShortName = "HBBA", ContactEmail = "office@example.com", ContactPhone = "0901234567", AddressText = "Hoa Binh", AdministratorName = "An Nguyen", AdministratorEmail = "admin@example.com" };

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(request));
        Assert.Empty(_iam.Calls);
        Assert.Equal(0, _store.Saves);
    }
}
