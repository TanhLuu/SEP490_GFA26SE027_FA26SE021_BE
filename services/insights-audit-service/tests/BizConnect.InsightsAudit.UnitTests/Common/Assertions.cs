using BizConnect.InsightsAudit.Domain.Rules;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Common;

public static class Expect
{
    /// <summary>Awaits a rejected call and checks its HTTP status and error code.</summary>
    public static async Task Failure(Func<Task> call, int status, string code)
    {
        var error = await Assert.ThrowsAsync<InsightsFailure>(call);
        Assert.Equal((Kind(status), code), (error.Kind, error.Code));
    }
    private static InsightsFailureKind Kind(int status) => status switch
    {
        400 => InsightsFailureKind.Invalid,
        401 => InsightsFailureKind.Unauthenticated,
        403 => InsightsFailureKind.Forbidden,
        404 => InsightsFailureKind.NotFound,
        409 => InsightsFailureKind.Conflict,
        410 => InsightsFailureKind.Gone,
        413 => InsightsFailureKind.TooLarge,
        429 => InsightsFailureKind.RateLimited,
        500 => InsightsFailureKind.Internal,
        502 => InsightsFailureKind.BadDependency,
        503 => InsightsFailureKind.Unavailable,
        504 => InsightsFailureKind.Timeout,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
