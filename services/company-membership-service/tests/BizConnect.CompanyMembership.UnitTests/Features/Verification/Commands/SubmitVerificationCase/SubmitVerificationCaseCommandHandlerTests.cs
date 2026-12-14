using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.SubmitVerificationCase;

public sealed class SubmitVerificationCaseCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Submit(CompanyVerificationCase row) =>
        new SubmitVerificationCaseCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, new FakeRegistrations(_w.Store)).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

    [Fact]
    public async Task LegalIdentityChangeNeedsEvidence()
    {
        var row = _w.Seed();
        row.ProposedLegalName = "New legal trading company";

        await Expect.Failure(() => Submit(row), "LEGAL_CHANGE_DOCUMENT_REQUIRED");
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, _w.Store.Rows<CompanyVerificationCase>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task ARemovedFileNoLongerCoversItsRequestedType()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        _w.Store.Seed(new CompanyVerificationDocument { DocumentId = Guid.NewGuid(), CaseId = row.CaseId, DocumentType = "ESTABLISHMENT", FileName = "decision.png", ContentType = "image/png", ObjectKey = "k", ChecksumSha256 = new string('a', 64), UploadedAt = TestData.Now.AddDays(-1), RemovedAt = TestData.Now });

        await Expect.Failure(() => Submit(row), "REQUESTED_DOCUMENTS_MISSING");
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, row.Status);
    }

    [Fact]
    public async Task NonDraftCaseCannotBeSubmitted()
    {
        var k = _w.Seed(VerificationCaseStatus.APPROVED);
        await Expect.Failure(() => Submit(k), "INVALID_VERIFICATION_TRANSITION");
    }

    [Fact]
    public async Task MissingCaseThrowsBusinessException()
    {
        await Assert.ThrowsAnyAsync<BusinessException>(() =>
            new SubmitVerificationCaseCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, new FakeRegistrations(_w.Store)).Handle(new(TestData.CompanyId, Guid.NewGuid(), new() { Version = 1 }), default));
    }
}
