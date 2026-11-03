using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.CountVerificationCases;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-04 Review change/reverification cases (SA)
public sealed class CountVerificationCasesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private CompanyVerificationCase Seed(VerificationCaseStatus status=VerificationCaseStatus.AWAITING_OWNER,VerificationCaseKind kind=VerificationCaseKind.CHANGE_REQUEST)
    {
        if(!_store.Rows<Company>().Any()) TestData.ApprovedBusiness(_store);
        if(!_store.Rows<RegistrationDocumentType>().Any()) _store.Seed(TestData.DocumentType());
        return _store.Seed(new CompanyVerificationCase { CaseId=Guid.NewGuid(),CompanyId=TestData.CompanyId,Kind=kind,Status=status,Reason="Update verified business information",ProposedDisplayName=kind==VerificationCaseKind.CHANGE_REQUEST ? "New business name" : null,RequestedDocumentTypes=kind==VerificationCaseKind.REVERIFICATION ? ["ESTABLISHMENT"] : [],OpenedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2),SubmittedAt=status==VerificationCaseStatus.SUBMITTED ? TestData.Now.AddDays(-1) : null,Version=2 });
    }

    [Fact, UnitCase("FN-022-04", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_04_UTCID04_CountsReviewAndOverdueQueues()
    {
        Seed(VerificationCaseStatus.SUBMITTED);
        var overdue = Seed(kind: VerificationCaseKind.REVERIFICATION);
        overdue.DueAt = TestData.Now;

        var result = await new CountVerificationCasesQueryHandler(_store, _actor, _clock).Handle(new(), default);

        Assert.Equal((1, 0, 1, 1), (result.Submitted, result.UnderReview, result.AwaitingOwner, result.Overdue));
        Assert.Equal(0, _store.Saves);
    }
}
