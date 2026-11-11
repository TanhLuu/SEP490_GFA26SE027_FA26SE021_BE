using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries;

// FN-012-04 Submit and track the association legal dossier
public sealed class GetOnboardingLegalTenantTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<Guid> Read() =>
        new GetOnboardingLegalTenantQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(_w.Store.Registration.AssociationRegistrationId), default);

    [Fact, UnitCase("FN-012-04", "UTCID06", "N", Pre = "Appointed AA during onboarding", Input = "Resolve the association for the legal step",
        Return = "The AA's association id", Exception = "None")]
    public async Task FN012_04_UTCID06_ResolvesAssignedAdministratorsTenant()
    {
        var result = await Read();

        Assert.Equal(TestData.TenantId, result);
    }
}
