using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries.ListMyRegistrations;

public sealed class ListMyRegistrationsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private FakeRegistrations Queries() => new(_store);
    private BusinessRegistration Seed(BusinessRegistrationStatus status=BusinessRegistrationStatus.DRAFT)
    {
        var company=TestData.Company(CompanyStatus.PENDING_VERIFICATION); company.VerifiedAt=null; _store.Seed(company);
        return _store.Seed(new BusinessRegistration { RegistrationId=Guid.NewGuid(),CompanyId=TestData.CompanyId,ApplicantAccountId=TestData.AccountId,Status=status,CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2),Version=2 });
    }

    [Fact]
    public async Task ListsOnlyAuthenticatedApplicantsDossier()
    {
        var row = Seed();
        var queries = Queries();

        var result = await new ListMyRegistrationsQueryHandler(_actor, queries).Handle(new(null, 1, 10), default);

        Assert.Equal(row.RegistrationId, Assert.Single(result.Items).RegistrationId);
        Assert.Equal((TestData.AccountId, (BusinessRegistrationStatus? )null, 1, 10), Assert.Single(queries.OwnCalls));
    }
}
