namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed class TenantSuspensionRequest
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.Range(0, long.MaxValue)]
    public long? Version { get; init; }

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(500)]
    public string Reason { get; init; } = "";
}
