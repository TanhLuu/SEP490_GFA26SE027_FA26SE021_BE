using System.Globalization;
using System.Net.Http.Json;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using Microsoft.Extensions.Configuration;

namespace BizConnect.InsightsAudit.Infrastructure.Integration;

/// <summary>Active memberships of every association, read from Company with a PLATFORM-scoped Insights token.</summary>
public sealed class CompanyEngagementMembers(OwnerProjectionSync owners) : IEngagementMemberSource
{
    public async Task<EngagementMemberPage> ActiveAsync(Guid? after, int size, Guid correlation, CancellationToken ct)
    {
        var path = "api/internal/insights/engagement-members?size=" + size.ToString(CultureInfo.InvariantCulture) +
            (after is { } cursor ? "&after=" + cursor.ToString("D") : "");
        var page = await owners.GetAsync<EngagementMemberPage>("company-membership-service", null, path, correlation, ct);
        ReportingRules.Require(page.Items.Count <= size && page.Items.All(x => x.TenantId != Guid.Empty && x.CompanyId != Guid.Empty && x.MembershipId != Guid.Empty) &&
            (page.Next is null || page.Next != Guid.Empty && page.Next != after), "SOURCE_CONTRACT_INVALID", 503);
        return page;
    }
}

/// <summary>In-app notice to the tenant's association administrators (IAM decides who they are) through Notification.</summary>
public sealed class HighRiskNotifier(HttpClient http, OwnerProjectionSync owners, IConfiguration config) : IHighRiskNotifier
{
    private sealed record Administrators(Guid TenantId, Guid[] AccountIds);

    public async Task NotifyAsync(AiRiskFact fact, Guid correlation, CancellationToken ct)
    {
        var key = config["NotificationInApp:KeyId"]; var credential = config["NotificationInApp:Credential"];
        var authority = config["NotificationInApp:AllowedAuthority"];
        Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var root);
        ReportingRules.Require(!string.IsNullOrWhiteSpace(authority) && root is not null &&
            root.Scheme == "https" && string.Equals(root.Authority, authority, StringComparison.OrdinalIgnoreCase) && root.AbsolutePath == "/" &&
            key is { Length: > 0 and <= 50 } && credential is { Length: >= 32 and <= 512 } && !credential.Any(char.IsWhiteSpace), "NOTIFICATION_NOT_CONFIGURED", 503);
        var administrators = await owners.GetAsync<Administrators>("iam-service", fact.TenantId,
            "api/internal/insights/tenant-administrators?tenantId=" + fact.TenantId.ToString("D"), correlation, ct);
        ReportingRules.Require(administrators.TenantId == fact.TenantId && administrators.AccountIds.Length <= 1000 &&
            administrators.AccountIds.All(x => x != Guid.Empty), "SOURCE_CONTRACT_INVALID", 503);
        if (administrators.AccountIds.Length == 0) return;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(root!, "/api/internal/notifications/in-app"));
        request.Headers.Add("X-Insights-Delivery-KeyId", key); request.Headers.Add("X-Insights-Delivery-Credential", credential);
        request.Headers.Add("X-Correlation-ID", correlation.ToString("D"));
        request.Content = JsonContent.Create(new
        {
            // One notice per analysis that made the member HIGH; a replay of it creates nothing new.
            eventId = ReportingRules.StableId($"engagement-high-risk:{fact.TenantId:D}:{fact.CompanyId:D}:{fact.SourceCalculatedAt:O}"),
            topicCode = "MEMBER_ENGAGEMENT_HIGH_RISK", tenantId = fact.TenantId,
            title = "Hội viên có mức hoạt động thấp",
            body = "Một hội viên vừa chuyển sang mức hoạt động thấp (điểm " + fact.Score.GetValueOrDefault().ToString("0.##", CultureInfo.InvariantCulture) +
                "/100). Mở trang Điểm hoạt động để xem chi tiết.",
            objectType = "COMPANY", objectId = fact.CompanyId, recipientAccountIds = administrators.AccountIds.Distinct().ToArray()
        });
        try
        {
            using var response = await http.SendAsync(request, ct);
            ReportingRules.Require(response.IsSuccessStatusCode, "NOTIFICATION_REJECTED", 503);
        }
        catch (HttpRequestException) { throw new InsightsFailure(503, "NOTIFICATION_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(503, "NOTIFICATION_UNAVAILABLE"); }
    }
}
