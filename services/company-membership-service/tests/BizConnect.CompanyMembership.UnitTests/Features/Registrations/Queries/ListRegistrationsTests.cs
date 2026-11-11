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

}
