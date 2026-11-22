using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListVerificationCases;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.ListVerificationCases;

public sealed class ListVerificationCasesQueryHandlerTests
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

    [Fact]
    public async Task PrioritizesOldestSubmittedCasesBeforeDrafts()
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

    [Fact]
    public async Task NonAdminCannotReadVerificationQueue()
    {
        _actor.SuperAdmin = false;
        var source = new FakeVerifications(_store);

        var error = await Assert.ThrowsAsync<BusinessException>(() => new ListVerificationCasesQueryHandler(_actor, _clock, source).Handle(new(null, null, false, null, 1, 10), default));

        Assert.Equal(403, error.Status);
        Assert.Equal(0, source.Reads);
    }
}
