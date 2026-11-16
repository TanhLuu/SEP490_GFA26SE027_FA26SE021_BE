using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

public sealed class PlatformPackagePolicy(OwnerProjectionSync client, HttpClient http, TimeProvider clock) : IInsightsPackagePolicy
{
    public async Task RequireAsync(Guid tenant, string code, CancellationToken ct)
    {
        ReportingRules.Require(tenant != Guid.Empty && code is "ADVANCED_ANALYTICS" or "REPORT_EXPORT" or "AI_ACCESS" or "B2B_NETWORKING" or "EVENT_CREATION" or "SURVEYS" or "VOTING", "INVALID_CAPABILITY");
        using var request = new HttpRequestMessage(HttpMethod.Get, client.Destination("platform-tenant-service",
            $"api/internal/package-capabilities/tenants/{tenant:D}/{code}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", client.Token("platform-tenant-service", tenant));
        request.Headers.Add("X-Correlation-Id", System.Diagnostics.Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("D"));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReportingRules.Require(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json"
                && response.Content.Headers.ContentLength is null or <= 16384, "PLATFORM_CAPABILITY_UNAVAILABLE", InsightsFailureKind.Unavailable);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream(); var block = new byte[4096]; int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 16384, "PLATFORM_CAPABILITY_INVALID", InsightsFailureKind.Unavailable);
                buffer.Write(block, 0, read);
            }
            using var json = JsonDocument.Parse(buffer.ToArray()); var r = json.RootElement;
            var at = r.GetProperty("evaluatedAt").GetDateTimeOffset(); var until = r.GetProperty("validUntil").GetDateTimeOffset();
            var now = clock.GetUtcNow();
            ReportingRules.Require(r.GetProperty("tenantId").GetGuid() == tenant && r.GetProperty("code").GetString() == code
                && at <= now.AddSeconds(15) && until > at && until <= at.AddSeconds(10) && now < until, "PLATFORM_CAPABILITY_INVALID", InsightsFailureKind.Unavailable);
            ReportingRules.Require(r.GetProperty("isEnabled").GetBoolean(), "PACKAGE_CAPABILITY_DISABLED", InsightsFailureKind.Forbidden);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "PLATFORM_CAPABILITY_UNAVAILABLE"); }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        { throw new InsightsFailure(InsightsFailureKind.Unavailable, "PLATFORM_CAPABILITY_UNAVAILABLE"); }
    }
}
