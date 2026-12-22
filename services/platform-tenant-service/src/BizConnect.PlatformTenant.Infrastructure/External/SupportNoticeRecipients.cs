using BizConnect.PlatformTenant.Application.Features.SupportNotifications;

namespace BizConnect.PlatformTenant.Infrastructure.External;

/// <summary>Asks IAM which accounts hold grants on one side; the service token is bound to the queried subject.</summary>
public sealed class SupportNoticeRecipients(PlatformMachineClient machine) : ISupportNoticeRecipients
{
    public Task<Guid[]> ForTenantAsync(Guid tenantId, string side, CancellationToken ct) =>
        ReadAsync($"tenantId={tenantId:D}&side={side}", tenantId, ct);

    public Task<Guid[]> ForCompanyAsync(Guid companyId, string side, CancellationToken ct) =>
        ReadAsync($"companyId={companyId:D}&side={side}", companyId, ct);

    public async Task<MemberOwnerPage> MemberOwnersAsync(Guid tenantId, Guid? after, CancellationToken ct)
    {
        var page = await machine.SendAsync("Company", HttpMethod.Get, $"api/internal/tenant-usage/{tenantId:D}/member-owner-accounts{(after is { } last ? $"?after={last:D}" : "")}",
            tenantId, AssociationDocumentRequirementsClient.CompanyReadScope, null, ct);
        var next = page.GetProperty("nextAfter");
        return new(page.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).ToArray(), next.ValueKind == System.Text.Json.JsonValueKind.Null ? null : next.GetGuid());
    }

    private async Task<Guid[]> ReadAsync(string query, Guid subject, CancellationToken ct)
    {
        var recipients = await machine.SendAsync("Iam", HttpMethod.Get, $"api/internal/platform-tenant/support-recipients?{query}", subject, "iam.support-recipients.read", null, ct);
        return recipients.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
    }
}
