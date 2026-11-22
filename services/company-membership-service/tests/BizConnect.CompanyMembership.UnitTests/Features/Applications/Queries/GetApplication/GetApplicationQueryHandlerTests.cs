using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries.GetApplication;

public sealed class GetApplicationQueryHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    [Fact]
    public async Task OwnerReadsApplicationAndApprovedEvidence()
    {
        var row = _w.Seed();

        var result = await new GetApplicationQueryHandler(_w.Actions()).Handle(new(row.ApplicationId), default);

        Assert.Equal(row.ApplicationId, result.Application.ApplicationId);
        Assert.NotNull(result.ApprovedBusinessRegistration);
        Assert.Equal(0, _w.Store.Saves);
    }
}
