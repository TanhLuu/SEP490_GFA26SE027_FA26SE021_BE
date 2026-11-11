using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-01 Create and submit an information change request
public sealed class SubmitVerificationCaseTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Submit(CompanyVerificationCase row) =>
        new SubmitVerificationCaseCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, new FakeRegistrations(_w.Store)).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

    [Fact, UnitCase("FN-022-01", "UTCID03", "A", Pre = "Change request proposes a new legal name; no document", Input = "Submit the request",
        Return = "Case stays AWAITING_OWNER", Exception = "BusinessException 400 LEGAL_CHANGE_DOCUMENT_REQUIRED")]
    public async Task FN022_01_UTCID03_LegalIdentityChangeNeedsEvidence()
    {
        var row = _w.Seed();
        row.ProposedLegalName = "New legal trading company";

        await Expect.Failure(() => Submit(row), "LEGAL_CHANGE_DOCUMENT_REQUIRED");
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, _w.Store.Rows<CompanyVerificationCase>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }

}
