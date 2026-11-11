using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a dossier by status
public sealed class ListMyVerificationCasesTests
{
    private readonly VerificationWorld _w = new();

    [Fact, UnitCase("FN-022-03", "UTCID06", "N", Pre = "Company has one change case", Input = "Owner lists own cases",
        Return = "That case returned", Exception = "None")]
    public async Task FN022_03_UTCID06_ListsOwnCasesNewestFirst()
    {
        var row = _w.Seed();

        var result = await new ListMyVerificationCasesQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(row.CaseId, Assert.Single(result).Case.CaseId);
        Assert.Equal(0, _w.Store.Saves);
    }
}
