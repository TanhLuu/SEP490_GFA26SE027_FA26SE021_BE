namespace BizConnect.PlatformTenant.Application.Common;
public sealed class ServiceUnavailableException(string message, Exception? innerException = null) : Exception(message, innerException);
