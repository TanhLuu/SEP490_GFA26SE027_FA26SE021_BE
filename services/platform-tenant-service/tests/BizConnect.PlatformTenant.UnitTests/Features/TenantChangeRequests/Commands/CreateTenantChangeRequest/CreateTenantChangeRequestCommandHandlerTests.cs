using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;

/// <summary>
/// A draft must not change the verified profile or reuse another association's tax ID.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public CreateTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Create(TenantChangeRequestInput? input = null) =>
        new CreateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, input ?? new("Business name changed", DisplayName: "New association")), default);

    [Fact]
    public async Task CreatesDraftWithoutChangingVerifiedProfile()
    {
        var old = _w.Store.Profile.DisplayName;

        var result = await Create();

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 1L, "New association"), (result.Request.Status, result.Request.Version, result.Request.ProposedDisplayName));
        Assert.Equal(old, _w.Store.Profile.DisplayName);
        Assert.Single(_w.Store.Requests);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task RefusesSecondOpenRequest()
    {
        _w.Store.Seed();

        await Assert.ThrowsAsync<ConflictException>(() => Create());
        Assert.Single(_w.Store.Requests);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Theory]
    [InlineData("0101248141001", "0101248141-001", null)]
    [InlineData("0101248142", null, "TENANT_TAX_ID_INVALID")]
    public async Task ProposedTaxIdMustBeIssuable(string taxId, string? stored, string? error)
    {
        if (error is null)
            Assert.Equal(stored, (await Create(new("Tax registration updated", TaxId: taxId))).Request.ProposedTaxId);
        else
        {
            var failure = await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(new("Tax registration updated", TaxId: taxId)));
            Assert.Equal(error, failure.Code);
            Assert.Empty(_w.Store.Requests);
        }
    }

    [Fact]
    public async Task ProposedTaxIdHeldByAnotherAssociationIsRefused()
    {
        _w.Store.TakenTaxIds.Add("0101248141");

        var failure = await Assert.ThrowsAsync<ConflictException>(() => Create(new("Tax registration updated", TaxId: "0101248141")));

        Assert.Equal("TENANT_TAX_ID_IN_USE", failure.Code);
        Assert.Empty(_w.Store.Requests);
    }
}
