using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-04 Review change/reverification cases (SA)
public sealed class GetVerificationCaseTests
{
    private readonly VerificationWorld _w = new();

    [Fact, UnitCase("FN-022-04", "UTCID09", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_04_UTCID09_ReturnsAuthorizedCaseWithCurrentValues()
    {
        var row = _w.Seed();

        var result = await new GetVerificationCaseQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(row.CaseId), default);

        Assert.Equal(row.CaseId, result.Case.CaseId);
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Single(result.UploadableDocuments);
        Assert.Equal(0, _w.Store.Saves);
    }
}
