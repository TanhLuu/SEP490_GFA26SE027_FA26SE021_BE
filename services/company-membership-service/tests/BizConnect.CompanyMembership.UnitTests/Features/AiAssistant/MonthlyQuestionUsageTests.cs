using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class MonthlyQuestionUsageTests
{

    [Fact, UnitCase("FN-028-01", "UTCID04", "N", Pre = "Question consumed this month and refunded next month", Input = "Count both monthly windows",
        Return = "Refund corrects original month; next month stays zero", Exception = "None")]
    public void FN028_01_UTCID04_LaterCompensationBelongsToOriginalConsumptionMonth()
    {
        var month = BizConnect.Time.VietnamTime.Month(TestData.Now);
        var id = Guid.NewGuid();
        MembershipAllowanceUsage[] entries = [new()
        {
            Id = id,
            Quantity = 1,
            CreatedAt = month.Start.AddDays(1)
        }, new()
        {
            Id = Guid.NewGuid(),
            Quantity = -1,
            ReleasesUsageId = id,
            CreatedAt = month.End.AddDays(1)
        }

        ];

        Assert.Equal(0, MonthlyQuestionUsage.Count(entries, month.Start, month.End));
        Assert.Equal(0, MonthlyQuestionUsage.Count(entries, month.End, month.End.AddMonths(1)));
    }
}
