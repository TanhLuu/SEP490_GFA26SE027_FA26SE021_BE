using System.Globalization;
using System.Net.Http.Json;
using BizConnect.Http;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.Extensions.Configuration;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>One in-app notice per association and day to the people who support its members: administrators and staff
/// holding INSIGHTS_REPORT_READ (IAM decides who they are).</summary>
public sealed class EngagementAlertNotifier(HttpClient http, OwnerProjectionSync owners, IConfiguration config) : IEngagementAlerts
{
    public const string Topic = "MEMBER_ENGAGEMENT_HIGH_RISK";
    public const string ObjectType = "MEMBER_ENGAGEMENT";
    private sealed record Administrators(Guid TenantId, Guid[] AccountIds);

    public async Task NotifyAsync(Guid tenant, DateOnly period, IReadOnlyList<string> companyNames, int count, CancellationToken ct)
    {
        var key = config["NotificationInApp:KeyId"]; var credential = config["NotificationInApp:Credential"];
        // This check never rejected user-info, query or fragment; kept as it was (see refactor report).
        var destination = TrustedEndpoint.TryResolve(config["NotificationInApp:BaseUrl"], config["NotificationInApp:AllowedAuthority"], new TrustedEndpointOptions
        {
            RejectUserInfo = false,
            RejectQuery = false,
            RejectFragment = false
        }, out var root);
        ReportingRules.Require(destination
            && key is { Length: > 0 and <= 50 } && credential is { Length: >= 32 and <= 512 } && !credential.Any(char.IsWhiteSpace),
            "NOTIFICATION_NOT_CONFIGURED", InsightsFailureKind.Unavailable);
        var administrators = await owners.GetAsync<Administrators>("iam-service", tenant,
            "api/internal/insights/tenant-administrators?tenantId=" + tenant.ToString("D"), Guid.NewGuid(), ct);
        ReportingRules.Require(administrators.TenantId == tenant && administrators.AccountIds.Length <= 1000
            && administrators.AccountIds.All(x => x != Guid.Empty), "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
        if (administrators.AccountIds.Length == 0) return;
        var names = companyNames.Count == 0 ? "" : " gồm " + string.Join(", ", companyNames) + (count > companyNames.Count ? "…" : "");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(root, "/api/internal/notifications/in-app"));
        request.Headers.Add("X-Insights-Delivery-KeyId", key);
        request.Headers.Add("X-Insights-Delivery-Credential", credential);
        request.Content = JsonContent.Create(new
        {
            // One notice per association and day: a rerun or retry the same day creates nothing new.
            eventId = ReportingRules.StableId($"engagement-attention:{tenant:D}:{period.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"),
            topicCode = Topic, tenantId = tenant,
            title = $"{count} hội viên cần quan tâm",
            body = $"Mô hình phân loại vừa ghi nhận {count} hội viên có khả năng không gia hạn{names}. Mở Gợi ý chăm sóc hội viên để xem lý do.",
            objectType = ObjectType, objectId = tenant, recipientAccountIds = administrators.AccountIds.Distinct().ToArray()
        });
        try
        {
            using var response = await http.SendAsync(request, ct);
            ReportingRules.Require(response.IsSuccessStatusCode, "NOTIFICATION_REJECTED", InsightsFailureKind.Unavailable);
        }
        catch (HttpRequestException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "NOTIFICATION_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "NOTIFICATION_UNAVAILABLE"); }
    }
}
