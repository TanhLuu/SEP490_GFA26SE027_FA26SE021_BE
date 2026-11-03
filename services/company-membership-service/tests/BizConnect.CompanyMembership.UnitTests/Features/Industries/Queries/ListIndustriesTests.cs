using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Queries;

// FN-023-01 Look up, create and edit industries
public sealed class ListIndustriesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();

    [Fact, UnitCase("FN-023-01", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN023_01_UTCID06_ReturnsActiveIndustriesForApplicant()
    {
        _store.Seed(TestData.Industry());
        var inactive = TestData.Industry("OLD");
        inactive.Status = ActiveStatus.INACTIVE;
        _store.Seed(inactive);

        var result = await new ListIndustriesQueryHandler(_actor, new FakeCompanyDirectory(_store)).Handle(new(null, 1, 10), default);

        Assert.Equal("IT", Assert.Single(result).Code);
        Assert.Contains("APPLICANT_REQUIRED", _actor.Checks);
        Assert.Equal(0, _store.Saves);
    }
}
