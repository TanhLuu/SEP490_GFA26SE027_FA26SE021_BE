using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries;

// FN-019-02 Submit, resubmit and track progress
public sealed class ListRegistrationsTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private FakeRegistrations Queries() => new(_store);
    private BusinessRegistration Seed(BusinessRegistrationStatus status=BusinessRegistrationStatus.DRAFT)
    {
        var company=TestData.Company(CompanyStatus.PENDING_VERIFICATION); company.VerifiedAt=null; _store.Seed(company);
        return _store.Seed(new BusinessRegistration { RegistrationId=Guid.NewGuid(),CompanyId=TestData.CompanyId,ApplicantAccountId=TestData.AccountId,Status=status,CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2),Version=2 });
    }

    [Fact, UnitCase("FN-019-02", "UTCID07", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN019_02_UTCID07_ReturnsSubmittedReviewQueue()
    {
        var row = Seed(BusinessRegistrationStatus.SUBMITTED);

        var result = await new ListRegistrationsQueryHandler(_actor, Queries()).Handle(new(null, null, 1, 10), default);

        Assert.Equal(row.RegistrationId, Assert.Single(result.Items).RegistrationId);
        Assert.Equal(0, _store.Saves);
    }
}
