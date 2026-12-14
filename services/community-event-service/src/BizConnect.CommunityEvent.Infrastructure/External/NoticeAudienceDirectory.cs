using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BizConnect.CommunityEvent.Infrastructure.External;
/// <summary>
/// Reads member owner accounts from Company Membership (100 member companies per page), narrowed by package or by
/// membership end date. Each owner comes with its company so a manager can see which companies have not read a notice.
/// </summary>
public sealed class NoticeAudienceDirectory(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config, IHostEnvironment environment)
    : INoticeAudienceDirectory, IMemberOwnerDirectory
{
    private const int MaxCountPages = 100;

    public Task<NoticeAudiencePage> PageAsync(AssociationNotice notice, int page, Guid? after, CancellationToken ct)
    {
        // An unsupported audience must never broaden to all members.
        var filter = notice.AudienceType switch
        {
            NoticeAudienceType.ALL_MEMBERS => "",
            NoticeAudienceType.MEMBERSHIP_PACKAGE when notice.PackageIds.Count > 0 => string.Concat(notice.PackageIds.Select(id => $"&packageIds={id:D}")),
            NoticeAudienceType.EXPIRING_MEMBERS when notice.ExpiringWithinDays is { } days => $"&expiringWithinDays={days}",
            _ => throw new ExternalDependencyUnavailableException()
        };
        return ReadAsync(notice.TenantId, page, after, filter, ct);
    }

    public async Task<int?> CountAsync(Guid tenant, CancellationToken ct)
    {
        try
        {
            var total = 0;
            Guid? after = null;
            for (var page = 1; page <= MaxCountPages; page++)
            {
                var found = await ReadAsync(tenant, page, after, "", ct);
                total += found.Owners.Select(x => x.AccountId).Distinct().Count();
                if (!found.HasMore)
                    return total;
                after = found.NextAfter;
            }
            return null;
        }
        catch (ExternalDependencyUnavailableException)
        {
            return null;
        }
    }

    private async Task<NoticeAudiencePage> ReadAsync(Guid tenant, int page, Guid? after, string filter, CancellationToken ct)
    {
        if (page is < 1 or > 10000)
            throw new ExternalDependencyUnavailableException();
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, $"api/internal/community/tenants/{tenant:D}/member-owner-accounts?page={page}{filter}{MemberOwnerCursor.Query(after)}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
        try
        {
            using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(NoticeAudienceDirectory)), request, ct, maxBytes: 524288)
                ?? throw new ExternalDependencyUnavailableException();
            var data = json.RootElement;
            if (data.GetProperty("tenantId").GetGuid() != tenant || data.GetProperty("page").GetInt32() != page)
                throw new ExternalDependencyUnavailableException();
            var owners = data.GetProperty("owners");
            if (owners.ValueKind != JsonValueKind.Array || owners.GetArrayLength() > 1000)
                throw new ExternalDependencyUnavailableException();
            var items = owners.EnumerateArray().Select(x => new NoticeOwner(x.GetProperty("companyId").GetGuid(), x.GetProperty("accountId").GetGuid())).ToArray();
            if (items.Any(x => x.CompanyId == Guid.Empty || x.AccountId == Guid.Empty))
                throw new ExternalDependencyUnavailableException();
            return new(items, data.GetProperty("hasMore").GetBoolean(), MemberOwnerCursor.Next(data));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
