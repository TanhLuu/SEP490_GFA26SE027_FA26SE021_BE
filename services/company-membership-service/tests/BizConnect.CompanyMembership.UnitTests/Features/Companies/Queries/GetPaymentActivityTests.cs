using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPaymentActivity;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

// FN-020-01 View and edit company profile
public sealed class GetPaymentActivityTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact, UnitCase("FN-020-01", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN020_01_UTCID04_ReturnsAuthoritativeCompanyStatusAndVersion()
    {
        _store.Seed(TestData.Company());

        var result = await new GetPaymentActivityQueryHandler(_store).Handle(new(TestData.CompanyId), default);

        Assert.NotNull(result);
        Assert.Equal((TestData.CompanyId, "ACTIVE", 3L), (result.ResourceId, result.Status, result.Version));
        Assert.Equal(0, _store.Saves);
    }
}
