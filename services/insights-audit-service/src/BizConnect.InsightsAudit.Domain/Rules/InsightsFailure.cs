namespace BizConnect.InsightsAudit.Domain.Rules;

public sealed class InsightsFailure(InsightsFailureKind kind, string code) : Exception(code)
{
    public InsightsFailureKind Kind { get; } = kind;
    public string Code { get; } = code;
}

public enum InsightsFailureKind
{
    Invalid, Unauthenticated, Forbidden, NotFound, Conflict, Gone, TooLarge, RateLimited, Internal, BadDependency, Unavailable, Timeout, Unprocessable
}
