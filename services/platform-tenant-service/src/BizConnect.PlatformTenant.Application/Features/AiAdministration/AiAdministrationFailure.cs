namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
public sealed class AiAdministrationFailure(int status, string code) : Exception("AI administration request failed.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
