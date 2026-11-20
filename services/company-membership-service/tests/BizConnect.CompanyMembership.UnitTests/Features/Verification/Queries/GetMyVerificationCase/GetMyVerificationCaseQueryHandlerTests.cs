using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.GetMyVerificationCase;

public sealed class GetMyVerificationCaseQueryHandlerTests
{
    private readonly VerificationWorld _w = new();

    [Fact]
    public async Task ReturnsAuthorizedCaseWithCurrentValues()
    {
        var row = _w.Seed();

        var result = await new GetMyVerificationCaseQueryHandler(_w.Actions(), _w.Actor).Handle(new(TestData.CompanyId, row.CaseId), default);

        Assert.Equal(row.CaseId, result.Case.CaseId);
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Single(result.UploadableDocuments);
        Assert.Equal(0, _w.Store.Saves);
    }
}
