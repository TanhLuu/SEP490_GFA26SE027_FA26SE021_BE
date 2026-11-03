using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries;

// FN-019-02 Submit, resubmit and track progress
public sealed class GetRegistrationTests
{
    private readonly RegistrationWorld _w = new();

    [Fact, UnitCase("FN-019-02", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN019_02_UTCID05_ReturnsOwnDossier()
    {
        var row = _w.Seed();

        var result = await new GetRegistrationQueryHandler(_w.Actions()).Handle(new(row.RegistrationId, false), default);

        Assert.Equal((row.RegistrationId, TestData.CompanyId), (result.Registration.RegistrationId, result.Company.CompanyId));
        Assert.Equal(0, _w.Store.Saves);
    }
}
