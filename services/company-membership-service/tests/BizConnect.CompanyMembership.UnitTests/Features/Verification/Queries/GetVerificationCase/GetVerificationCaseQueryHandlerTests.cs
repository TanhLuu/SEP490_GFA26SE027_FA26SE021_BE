using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.GetVerificationCase;

public sealed class GetVerificationCaseQueryHandlerTests
{
    private readonly VerificationWorld _w = new();

    [Fact]
    public async Task ReturnsAuthorizedCaseWithCurrentValues()
    {
        var row = _w.Seed();

        var result = await new GetVerificationCaseQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(row.CaseId), default);

        Assert.Equal(row.CaseId, result.Case.CaseId);
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Single(result.UploadableDocuments);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task ThePlatformAlsoSeesReviewedFilesTheOwnerRemoved()
    {
        var row = _w.Seed();
        var removed = _w.Store.Seed(new Domain.Entities.CompanyVerificationDocument { DocumentId = Guid.NewGuid(), CaseId = row.CaseId, DocumentType = "ESTABLISHMENT", FileName = "old.png", ContentType = "image/png", ObjectKey = "k", ChecksumSha256 = new string('a', 64), UploadedAt = TestData.Now.AddDays(-1), RemovedAt = TestData.Now });

        var platform = await new GetVerificationCaseQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(row.CaseId), default);
        var owner = await new Application.Features.Verification.Queries.GetMyVerificationCase.GetMyVerificationCaseQueryHandler(_w.Actions(), _w.Actor).Handle(new(TestData.CompanyId, row.CaseId), default);

        Assert.Equal(removed.RemovedAt, Assert.Single(platform.Documents).RemovedAt);
        Assert.Empty(owner.Documents);
    }
}
