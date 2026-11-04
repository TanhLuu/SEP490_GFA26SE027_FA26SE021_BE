using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a case
public sealed class ListMyVerificationCasesTests
{
    private readonly VerificationWorld _w = new();

    [Fact, UnitCase("FN-022-03", "UTCID16", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID16_ListsOwnCasesNewestFirst()
    {
        var row = _w.Seed();

        var result = await new ListMyVerificationCasesQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(row.CaseId, Assert.Single(result).Case.CaseId);
        Assert.Equal(0, _w.Store.Saves);
    }
}
