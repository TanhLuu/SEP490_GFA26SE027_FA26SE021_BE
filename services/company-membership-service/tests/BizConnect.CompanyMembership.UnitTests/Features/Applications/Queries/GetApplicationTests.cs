using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries;

// FN-025-01 View options and submit a membership application
public sealed class GetApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    [Fact, UnitCase("FN-025-01", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN025_01_UTCID05_OwnerReadsApplicationAndApprovedEvidence()
    {
        var row = _w.Seed();

        var result = await new GetApplicationQueryHandler(_w.Actions()).Handle(new(row.ApplicationId), default);

        Assert.Equal(row.ApplicationId, result.Application.ApplicationId);
        Assert.NotNull(result.ApprovedBusinessRegistration);
        Assert.Equal(0, _w.Store.Saves);
    }
}
