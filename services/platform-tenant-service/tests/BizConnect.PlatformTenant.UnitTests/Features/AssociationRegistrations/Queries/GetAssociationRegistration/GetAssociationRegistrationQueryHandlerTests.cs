using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetAssociationRegistration;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationRegistrations.Queries.GetAssociationRegistration;

public sealed class GetAssociationRegistrationQueryHandlerTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly TestAccount _actor = new();

    private Task<AssociationRegistrationResponse> Read() =>
        new GetAssociationRegistrationQueryHandler(_store, _actor).Handle(new(_store.Registration!.AssociationRegistrationId), default);

    [Fact]
    public async Task ReturnsOwnRegistration()
    {
        var result = await Read();

        Assert.Equal(_store.Registration!.AssociationRegistrationId, result.AssociationRegistrationId);
        Assert.Equal(TestData.AccountId, result.SubmittedByAccountId);
    }

    [Fact]
    public async Task HidesAnotherAccountsRegistration()
    {
        _actor.AccountId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Read());
    }
}
