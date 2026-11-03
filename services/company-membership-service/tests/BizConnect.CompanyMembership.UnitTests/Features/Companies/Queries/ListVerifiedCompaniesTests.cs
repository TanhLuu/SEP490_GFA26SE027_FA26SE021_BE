using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

// FN-021-01 Look up approved company profiles (SA)
public sealed class ListVerifiedCompaniesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();

    [Fact, UnitCase("FN-021-01", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN021_01_UTCID03_ForwardsValidatedDirectoryFilters()
    {
        _store.Seed(TestData.Company());
        var directory = new FakeCompanyDirectory(_store);

        var result = await new ListVerifiedCompaniesQueryHandler(_actor, directory).Handle(new(CompanyStatus.ACTIVE, "Hoa Binh", 1, 10), default);

        Assert.Equal(TestData.CompanyId, Assert.Single(result.Items).CompanyId);
        Assert.Equal((CompanyStatus.ACTIVE, "Hoa Binh", 1, 10), Assert.Single(directory.Calls));
    }

    [Fact, UnitCase("FN-021-01", "UTCID04", "A", Pre = "Caller not platform administrator", Input = "Valid request",
        Return = "No directory read", Exception = "BusinessException:403")]
    public async Task FN021_01_UTCID04_NonAdminCannotReadDirectory()
    {
        _actor.SuperAdmin = false;
        var directory = new FakeCompanyDirectory(_store);

        var error = await Assert.ThrowsAsync<BusinessException>(() => new ListVerifiedCompaniesQueryHandler(_actor, directory).Handle(new(null, null, 1, 10), default));

        Assert.Equal(403, error.Status);
        Assert.Empty(directory.Calls);
    }
}
