using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.ListMyVerificationCases;

public sealed class ListMyVerificationCasesQueryHandlerTests
{
    private readonly VerificationWorld _w = new();

    [Fact]
    public async Task ListsOwnCasesNewestFirst()
    {
        var row = _w.Seed();

        var result = await new ListMyVerificationCasesQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(row.CaseId, Assert.Single(result).Case.CaseId);
        Assert.Equal(0, _w.Store.Saves);
    }
}
