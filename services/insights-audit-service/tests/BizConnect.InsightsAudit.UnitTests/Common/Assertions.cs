using BizConnect.InsightsAudit.Domain.Rules;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Common;

public static class Expect
{
    /// <summary>Awaits a rejected call and checks its HTTP status and error code.</summary>
    public static async Task Failure(Func<Task> call, int status, string code)
    {
        var error = await Assert.ThrowsAsync<InsightsFailure>(call);
        Assert.Equal((status, code), (error.Status, error.Code));
    }
}
