using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
namespace BizConnect.InsightsAudit.Infrastructure.Integration;
public sealed class AiEngagementAnalyzer(HttpClient http,OwnerProjectionSync owners,TimeProvider clock):IEngagementAnalyzer
{
    private sealed record Membership([property:JsonRequired] Guid TenantId,[property:JsonRequired] Guid CompanyId,[property:JsonRequired] Guid MembershipId,[property:JsonRequired] bool MembershipActive,[property:JsonRequired] DateTimeOffset CapturedAt);
    private sealed record Activity([property:JsonRequired] Guid TenantId,[property:JsonRequired] Guid CompanyId,[property:JsonRequired] int AttendedEvents,[property:JsonRequired] int RespondedSurveys,[property:JsonRequired] DateTimeOffset WindowStart,[property:JsonRequired] DateTimeOffset WindowEnd,[property:JsonRequired] DateTimeOffset CapturedAt);
    private sealed record Result(
        [property:JsonPropertyName("tenant_id"),JsonRequired] Guid Tenant,
        [property:JsonPropertyName("company_id"),JsonRequired] Guid Company,
        [property:JsonPropertyName("membership_id"),JsonRequired] Guid Membership,
        [property:JsonPropertyName("score"),JsonRequired] decimal Score,
        [property:JsonPropertyName("risk_level"),JsonRequired] string Risk,
        [property:JsonPropertyName("explanation_summary"),JsonRequired] string Explanation,
        [property:JsonPropertyName("calculated_at"),JsonRequired] DateTimeOffset At,
        [property:JsonPropertyName("calculation_version"),JsonRequired] string Version,
        [property:JsonPropertyName("analysis_id"),JsonRequired] Guid Id,
        [property:JsonPropertyName("duplicate"),JsonRequired] bool Duplicate);
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=8};
    public async Task<AiRiskFact> AnalyzeAsync(Guid tenant,Guid company,Guid correlation,CancellationToken ct)
    {
        var end=clock.GetUtcNow();var start=end.AddDays(-30);
        var path="api/internal/insights/engagement/"+company.ToString("D")+"?tenantId="+tenant.ToString("D");
        var member=await owners.GetAsync<Membership>("company-membership-service",tenant,path,correlation,ct);
        var activity=await owners.GetAsync<Activity>("community-event-service",tenant,path+"&start="+Uri.EscapeDataString(start.ToString("O"))+"&end="+Uri.EscapeDataString(end.ToString("O")),correlation,ct);
        ReportingRules.Require(member.TenantId==tenant&&member.CompanyId==company&&member.MembershipId!=Guid.Empty&&
            activity.TenantId==tenant&&activity.CompanyId==company&&activity.WindowStart==start&&activity.WindowEnd==end&&
            activity.AttendedEvents is >=0 and <=1000000&&activity.RespondedSurveys is >=0 and <=1000000&&
            member.CapturedAt>=end&&activity.CapturedAt>=end&&member.CapturedAt<=clock.GetUtcNow().AddSeconds(15)&&activity.CapturedAt<=clock.GetUtcNow().AddSeconds(15),"SOURCE_CONTRACT_INVALID",503);
        // Strict allowlist. No names, answers, private chat, files or financial fields.
        var body=new{tenant_id=tenant,company_id=company,membership_id=member.MembershipId,membership_active=member.MembershipActive,
            attended_events=activity.AttendedEvents,responded_surveys=activity.RespondedSurveys,window_start=start,window_end=end,
            membership_captured_at=member.CapturedAt,activity_captured_at=activity.CapturedAt};
        using var request=new HttpRequestMessage(HttpMethod.Post,owners.Destination("ai-service","internal/ai/engagement/risk")){Content=JsonContent.Create(body)};
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",owners.Token("ai-service",tenant,"ai.engagement.analyze"));
        request.Headers.Add("X-Correlation-Id",correlation.ToString("D"));
        request.Headers.Add("Idempotency-Key",Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body))).ToLowerInvariant());
        try{
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
            ReportingRules.Require(response.IsSuccessStatusCode&&response.Content.Headers.ContentType?.MediaType=="application/json","AI_DEPENDENCY_UNAVAILABLE",503);
            ReportingRules.Require(response.Content.Headers.ContentLength is null or <=8192,"AI_CONTRACT_INVALID",503);
            await using var source=await response.Content.ReadAsStreamAsync(ct);using var buffer=new MemoryStream();var block=new byte[1024];int read;
            while((read=await source.ReadAsync(block,ct))>0){ReportingRules.Require(buffer.Length+read<=8192,"AI_CONTRACT_INVALID",503);buffer.Write(block,0,read);}
            var result=JsonSerializer.Deserialize<Result>(buffer.ToArray(),Json)??throw new InsightsFailure(503,"AI_CONTRACT_INVALID");
            ReportingRules.Require(result.Tenant==tenant&&result.Company==company&&result.Membership==member.MembershipId&&result.Id!=Guid.Empty&&
                result.Version=="engagement-risk-v1"&&result.Score is >=0 and <=100&&result.Risk is "LOW" or "MEDIUM" or "HIGH"&&
                result.Explanation is {Length:>0 and <=512}&&result.At.Offset==TimeSpan.Zero&&result.At> DateTimeOffset.UnixEpoch&&result.At<=clock.GetUtcNow().AddSeconds(15),"AI_CONTRACT_INVALID",503);
            ReportingRules.Require(result.Score>=70?result.Risk=="LOW":result.Score>=40?result.Risk=="MEDIUM":result.Risk=="HIGH","AI_CONTRACT_INVALID",503);
            // Validate contract shape/range; never derive a score from labels or owner data here.
            return new(result.Tenant,result.Company,result.Membership,result.Score,result.Risk,result.Explanation,result.At);
        }catch(HttpRequestException){throw new InsightsFailure(503,"AI_DEPENDENCY_UNAVAILABLE");}
        catch(JsonException){throw new InsightsFailure(503,"AI_CONTRACT_INVALID");}
        catch(OperationCanceledException)when(!ct.IsCancellationRequested){throw new InsightsFailure(503,"AI_DEPENDENCY_UNAVAILABLE");}
    }
}
