using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class AllowanceFieldsTests
{
    private readonly TestActor _actor=new();

    [Fact, UnitCase("FN-028-01", "UTCID09", "N", Pre = "Package benefit configuration", Input = "List allowance fields",
        Return = "4 implemented fields including aiQuestionsPerMonth", Exception = "None")]
    public async Task FN028_01_UTCID09_ReturnsOnlyImplementedAllowanceFields()
    {
        var result = await new AllowanceFieldsQueryHandler(_actor).Handle(new(), default);

        Assert.Equal(4, result.Count);
        Assert.Contains(result, f => f.FieldName == "aiQuestionsPerMonth");
        Assert.Contains("APPLICANT_REQUIRED", _actor.Checks);
    }
}
