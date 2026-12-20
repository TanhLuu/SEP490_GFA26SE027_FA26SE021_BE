using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;

/// <summary>
/// Only the assigned administrator can open the legal dossier for an established association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetOnboardingLegalTenantQueryHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<Guid> Read() =>
        new GetOnboardingLegalTenantQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(_w.Store.Registration.AssociationRegistrationId), default);

    [Fact]
    public async Task ResolvesAssignedAdministratorsTenant()
    {
        var result = await Read();

        Assert.Equal(TestData.TenantId, result);
    }

    [Fact]
    public async Task AnotherAdministratorCannotDiscoverTheAssignedTenant()
    {
        _w.Actor.AccountId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Read());
    }

    [Fact]
    public async Task PlatformAdministratorCannotUseTheOnboardingWorkspace()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ForbiddenException>(() => Read());
    }
}
