namespace BizConnect.IAM.Application.Abstractions;
public interface ITenantMutationGate
{
    Task<string?> DenialAsync(Guid tenantId, CancellationToken ct);
}
