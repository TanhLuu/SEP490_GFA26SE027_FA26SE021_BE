namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
public sealed class AiAdministrationFailure(int status, string code, string? detail = null) : Exception(detail ?? "AI administration request failed.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
