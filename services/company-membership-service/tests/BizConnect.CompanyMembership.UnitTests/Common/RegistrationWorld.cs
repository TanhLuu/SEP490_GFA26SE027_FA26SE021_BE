using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class RegistrationWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal readonly FakeDocuments Files=new();
    internal FakeRegistrations Queries() => new(Store);
    internal RegistrationActions Actions() => new(Store,Actor,Clock,Files,Store,Queries());
    internal BusinessRegistration Seed(BusinessRegistrationStatus status=BusinessRegistrationStatus.DRAFT)
    {
        var company=TestData.Company(CompanyStatus.PENDING_VERIFICATION); company.VerifiedAt=null; Store.Seed(company);
        return Store.Seed(new BusinessRegistration { RegistrationId=Guid.NewGuid(),CompanyId=TestData.CompanyId,ApplicantAccountId=TestData.AccountId,Status=status,CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2),Version=2 });
    }
}
