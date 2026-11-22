using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries.AllowanceFields;

public sealed class AllowanceFieldsQueryHandlerTests
{
    private readonly TestActor _actor=new();

    [Fact]
    public async Task ReturnsOnlyImplementedAllowanceFields()
    {
        var result = await new AllowanceFieldsQueryHandler(_actor).Handle(new(), default);

        Assert.Equal(4, result.Count);
        Assert.Contains(result, f => f.FieldName == "aiQuestionsPerMonth");
        Assert.Contains("APPLICANT_REQUIRED", _actor.Checks);
    }
}
