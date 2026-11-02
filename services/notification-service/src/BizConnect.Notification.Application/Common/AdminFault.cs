namespace BizConnect.Notification.Application.Common;

/// <summary>A rejected request: the HTTP status and the stable error code the API returns.</summary>
public sealed class AdminFault(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
