using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries;

// FN-028-04 Enforce membership allowances and platform quotas
public sealed class AllowanceFieldsTests
{
    private readonly TestActor _actor=new();

    [Fact, UnitCase("FN-028-04", "UTCID10", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_04_UTCID10_ReturnsOnlyImplementedAllowanceFields()
    {
        var result = await new AllowanceFieldsQueryHandler(_actor).Handle(new(), default);

        Assert.Equal(4, result.Count);
        Assert.Contains(result, f => f.FieldName == "aiQuestionsPerMonth");
        Assert.Contains("APPLICANT_REQUIRED", _actor.Checks);
    }
}
