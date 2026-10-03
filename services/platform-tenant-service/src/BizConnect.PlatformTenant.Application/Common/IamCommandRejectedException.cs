namespace BizConnect.PlatformTenant.Application.Common;

public sealed class IamCommandRejectedException : Exception
{
    public IamCommandRejectedException(string? errorCode)
        : base("IAM rejected the tenant-access command; operational review is required.")
    {
        // Never retain remote free-text messages, credentials or stack traces.
        ErrorCode = !string.IsNullOrWhiteSpace(errorCode)
            && errorCode.Length <= 80
            && errorCode.All(character => character is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')
                ? errorCode
                : "IAM_REJECTION_UNSPECIFIED";
    }

    public string ErrorCode { get; }
}
