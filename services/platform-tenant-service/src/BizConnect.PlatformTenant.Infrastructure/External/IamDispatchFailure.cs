

namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed record IamDispatchFailure(bool Retryable, string ErrorCode, string SafeMessage);
