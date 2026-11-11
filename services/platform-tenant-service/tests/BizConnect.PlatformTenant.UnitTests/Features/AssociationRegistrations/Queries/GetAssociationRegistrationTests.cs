using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetAssociationRegistration;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationRegistrations.Queries;

// FN-012-03 Track and complete activation
public sealed class GetAssociationRegistrationTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly TestAccount _actor = new();

    private Task<AssociationRegistrationResponse> Read() =>
        new GetAssociationRegistrationQueryHandler(_store, _actor).Handle(new(_store.Registration!.AssociationRegistrationId), default);

    [Fact, UnitCase("FN-012-03", "UTCID01", "N", Pre = "Applicant has an association registration", Input = "Open own registration",
        Return = "Own registration returned", Exception = "None")]
    public async Task FN012_03_UTCID01_ReturnsOwnRegistration()
    {
        var result = await Read();

        Assert.Equal(_store.Registration!.AssociationRegistrationId, result.AssociationRegistrationId);
        Assert.Equal(TestData.AccountId, result.SubmittedByAccountId);
    }

    [Fact, UnitCase("FN-012-03", "UTCID15", "A", Pre = "Registration belongs to another account", Input = "Registration id",
        Return = "No data disclosed", Exception = "NotFoundException")]
    public async Task FN012_03_UTCID15_HidesAnotherAccountsRegistration()
    {
        _actor.AccountId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Read());
    }
}
