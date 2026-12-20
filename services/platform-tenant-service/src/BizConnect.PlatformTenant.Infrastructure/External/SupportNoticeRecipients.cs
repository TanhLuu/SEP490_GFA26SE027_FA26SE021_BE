using BizConnect.PlatformTenant.Application.Features.SupportNotifications;

namespace BizConnect.PlatformTenant.Infrastructure.External;

/// <summary>Asks IAM which accounts hold grants on one side; the service token is bound to the queried subject.</summary>
public sealed class SupportNoticeRecipients(PlatformMachineClient machine) : ISupportNoticeRecipients
{
    public Task<Guid[]> ForTenantAsync(Guid tenantId, string side, CancellationToken ct) =>
        ReadAsync($"tenantId={tenantId:D}&side={side}", tenantId, ct);

    public Task<Guid[]> ForCompanyAsync(Guid companyId, string side, CancellationToken ct) =>
        ReadAsync($"companyId={companyId:D}&side={side}", companyId, ct);

    private async Task<Guid[]> ReadAsync(string query, Guid subject, CancellationToken ct)
    {
        var recipients = await machine.SendAsync("Iam", HttpMethod.Get, $"api/internal/platform-tenant/support-recipients?{query}", subject, "iam.support-recipients.read", null, ct);
        return recipients.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
    }
}
