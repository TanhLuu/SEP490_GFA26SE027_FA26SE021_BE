using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a dossier by status
public sealed class GetMyVerificationCaseTests
{
    private readonly VerificationWorld _w = new();

    [Fact, UnitCase("FN-022-03", "UTCID04", "N", Pre = "Own change case", Input = "Owner opens the case",
        Return = "Case, current values and uploadable document types returned", Exception = "None")]
    public async Task FN022_03_UTCID04_ReturnsAuthorizedCaseWithCurrentValues()
    {
        var row = _w.Seed();

        var result = await new GetMyVerificationCaseQueryHandler(_w.Actions(), _w.Actor).Handle(new(TestData.CompanyId, row.CaseId), default);

        Assert.Equal(row.CaseId, result.Case.CaseId);
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Single(result.UploadableDocuments);
        Assert.Equal(0, _w.Store.Saves);
    }
}
