using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListVerificationCases;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-04 Review change/reverification applications
public sealed class ListVerificationCasesTests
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

    [Fact, UnitCase("FN-022-04", "UTCID06", "N", Pre = "One draft case and one case submitted yesterday", Input = "SA lists the verification queue",
        Return = "Submitted case first, then the draft; total 2", Exception = "None")]
    public async Task FN022_04_UTCID06_PrioritizesOldestSubmittedCasesBeforeDrafts()
    {
        var draft = Seed();
        draft.UpdatedAt = TestData.Now;
        var submitted = Seed(VerificationCaseStatus.SUBMITTED);
        submitted.SubmittedAt = TestData.Now.AddDays(-1);
        var source = new FakeVerifications(_store);

        var result = await new ListVerificationCasesQueryHandler(_actor, _clock, source).Handle(new(null, null, false, null, 1, 10), default);

        Assert.Equal(new[] { submitted.CaseId, draft.CaseId }, result.Items.Select(i => i.CaseId));
        Assert.Equal(2, result.Total);
        Assert.Equal(1, source.Reads);
    }

    [Fact, UnitCase("FN-022-04", "UTCID13", "A", Pre = "Caller is not SA", Input = "List the verification queue",
        Return = "Queue not read", Exception = "BusinessException 403")]
    public async Task FN022_04_UTCID13_NonAdminCannotReadVerificationQueue()
    {
        _actor.SuperAdmin = false;
        var source = new FakeVerifications(_store);

        var error = await Assert.ThrowsAsync<BusinessException>(() => new ListVerificationCasesQueryHandler(_actor, _clock, source).Handle(new(null, null, false, null, 1, 10), default));

        Assert.Equal(403, error.Status);
        Assert.Equal(0, source.Reads);
    }
}
