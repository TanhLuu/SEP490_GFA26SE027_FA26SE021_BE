using BizConnect.Contracts.Iam.V1;
using BizConnect.PlatformTenant.Application.Common;
using Grpc.Core;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed record IamDispatchFailure(bool Retryable, string ErrorCode, string SafeMessage);

public static class IamTenantAccessFailureClassifier
{
    public static void EnsureSuccess(AssociationAdminAccessResponse response)
    {
        if (!response.Succeeded && !response.AlreadyApplied)
        {
            // The current contract has no retryability signal for business rejections.
            // Unknown business codes also fail closed; do not invent IAM semantics.
            throw new IamCommandRejectedException(response.ErrorCode);
        }
    }

    public static Exception MapTransportFailure(RpcException exception) =>
        exception.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Cancelled
            ? new ServiceUnavailableException("IAM tenant-access service is temporarily unavailable.", exception)
            : new IamCommandRejectedException($"GRPC_{exception.StatusCode.ToString().ToUpperInvariant()}");

    public static IamDispatchFailure Classify(Exception exception) => exception switch
    {
        IamCommandRejectedException rejected => new(false, rejected.ErrorCode, rejected.Message),
        ServiceUnavailableException => new(true, "IAM_DEPENDENCY_UNAVAILABLE", "IAM delivery failed; retry scheduled."),
        _ => new(false, "IAM_DISPATCH_UNCLASSIFIED", "Unclassified delivery failure; operational review is required.")
    };
}
