using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>An administrator account stays bound to its association, a closed one included, because reopening gives the
/// same account its access back. Only a setup cancelled before activation (RELEASE) ends the binding.</summary>
public static class AssociationAdminBinding
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <param name="exceptTenantId">The association asking about its own administrator, left out of the check.</param>
    public static async Task<bool> ExistsAsync(IProvisioningLedger ledger, Guid accountId, Guid? exceptTenantId, CancellationToken ct) =>
        (await ledger.ProcessedForAccountAsync(PlatformTenantAccessCommandHandler.EventType, accountId, ct))
            .Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(Json)!)
            .Where(x => x.AccountId == accountId && x.TenantId != exceptTenantId).GroupBy(x => x.TenantId)
            .Any(g => g.MaxBy(x => x.LifecycleVersion)!.Action != "RELEASE");
}
