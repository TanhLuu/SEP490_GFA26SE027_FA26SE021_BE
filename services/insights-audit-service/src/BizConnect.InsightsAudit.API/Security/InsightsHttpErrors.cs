using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.API.Security;

public static class InsightsHttpErrors
{
    public static int Status(InsightsFailureKind kind) => kind switch
    {
        InsightsFailureKind.Invalid => 400,
        InsightsFailureKind.Unauthenticated => 401,
        InsightsFailureKind.Forbidden => 403,
        InsightsFailureKind.NotFound => 404,
        InsightsFailureKind.Conflict => 409,
        InsightsFailureKind.Gone => 410,
        InsightsFailureKind.TooLarge => 413,
        InsightsFailureKind.RateLimited => 429,
        InsightsFailureKind.Internal => 500,
        InsightsFailureKind.BadDependency => 502,
        InsightsFailureKind.Unavailable => 503,
        InsightsFailureKind.Timeout => 504,
        InsightsFailureKind.Unprocessable => 422,
        _ => 500
    };
}
