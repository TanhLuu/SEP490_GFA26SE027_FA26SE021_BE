using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.External;
/// <summary>Reads what other services know about one association; each call has its own read-only scope.</summary>
public sealed class TenantLifecycleFacts(PlatformMachineClient machine, ILogger<TenantLifecycleFacts> logger) : ITenantLifecycleFacts
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<AssociationAdministratorState> AdministratorAsync(Guid tenantId, Guid accountId, CancellationToken ct) =>
        await ReadAsync<AssociationAdministratorState>("Iam", $"api/internal/platform-tenant/access/administrator?tenantId={tenantId:D}&accountId={accountId:D}", tenantId, "iam.tenant-access.manage", ct)
            is { } state && state.TenantId == tenantId && state.AccountId == accountId
            ? state : throw new ServiceUnavailableException("Chưa kiểm tra được tài khoản quản trị viên hiệp hội. Vui lòng thử lại.");

    public async Task<TenantCommunityFacts?> CommunityAsync(Guid tenantId, CancellationToken ct) =>
        await ReadAsync<TenantCommunityFacts>("Community", $"api/internal/tenant-lifecycle/{tenantId:D}", tenantId, "community.tenant-lifecycle.read", ct)
            is { OpenVotes: >= 0, UpcomingEvents: >= 0, RunningEvents: >= 0, AwaitingOutcomeEvents: >= 0, UnsettledPaidEvents: >= 0, UnrecordedRefunds: >= 0 } facts ? facts : null;

    public async Task<TenantBillingFacts?> BillingAsync(Guid tenantId, CancellationToken ct) =>
        await ReadAsync<TenantBillingFacts>("Billing", $"api/internal/billing/tenant-lifecycle/{tenantId:D}", tenantId, "billing.tenant-lifecycle.read", ct)
            is { PendingInvoices: >= 0, UnreconciledPayments: >= 0 } facts ? facts : null;

    public async Task<int?> ActiveMembersAsync(Guid tenantId, CancellationToken ct) =>
        (await ReadAsync<MemberCount>("Company", $"api/internal/tenant-usage/{tenantId:D}", tenantId, AssociationDocumentRequirementsClient.CompanyReadScope, ct))?.ActiveMembers;

    private sealed record MemberCount(int ActiveMembers);

    private async Task<T?> ReadAsync<T>(string destination, string path, Guid tenantId, string scope, CancellationToken ct) where T : class
    {
        try
        {
            return (await machine.SendAsync(destination, HttpMethod.Get, path, tenantId, scope, null, ct)).Deserialize<T>(Json);
        }
        catch (Exception error)when (error is HttpRequestException or JsonException or InvalidOperationException or IOException || error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Lifecycle facts from {Destination} are unavailable: {Reason}.", destination, error.Message);
            return null;
        }
    }
}
