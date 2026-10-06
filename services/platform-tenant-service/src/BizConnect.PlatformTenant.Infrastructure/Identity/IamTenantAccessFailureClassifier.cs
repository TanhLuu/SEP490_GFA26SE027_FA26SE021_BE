using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed record IamDispatchFailure(bool Retryable, string ErrorCode, string SafeMessage);

public static class IamTenantAccessFailureClassifier
{
    public static IamDispatchFailure Classify(Exception exception) => exception switch
    {
        IamCommandRejectedException rejected => new(false, rejected.ErrorCode, rejected.Message),
        HttpRequestException http when http.StatusCode is null || (int)http.StatusCode >= 500 || (int)http.StatusCode == 429 => new(true, "IAM_DEPENDENCY_UNAVAILABLE", "IAM delivery failed; retry scheduled."),
        OperationCanceledException => new(true, "IAM_TIMEOUT", "IAM delivery timed out; retry scheduled."),
        ServiceUnavailableException => new(true, "IAM_DEPENDENCY_UNAVAILABLE", "IAM delivery failed; retry scheduled."),
        _ => new(false, "IAM_DISPATCH_UNCLASSIFIED", "Unclassified delivery failure; operational review is required.")
    };
}
