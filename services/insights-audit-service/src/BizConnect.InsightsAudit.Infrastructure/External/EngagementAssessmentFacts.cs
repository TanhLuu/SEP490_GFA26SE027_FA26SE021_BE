using System.Globalization;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Owner measurements only. No IAM reads, weights, caps, score calculation or risk thresholds.</summary>
public sealed class EngagementAssessmentFacts(OwnerProjectionSync owners,TimeProvider clock,IInsightsPackagePolicy? access=null):IEngagementAssessmentFacts
{
    private sealed record Period(DateTimeOffset Start,DateTimeOffset End,Guid PackageId);
    private sealed record Context(string? CompanyName,string[] Industries,int ActiveSellPosts);
    private sealed record Source(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,
        DateTimeOffset CapturedAt,Dictionary<string,decimal> Signals,Guid? MembershipId,
        Dictionary<string,bool>? Availability=null,MembershipRenewalFact? Renewal=null,Period[]? MembershipPeriods=null,
        Dictionary<string,decimal>? OpportunityCounts=null,Context? Context=null,DateTimeOffset? JoinedAt=null);
    private sealed record Payment(Guid TenantId,Guid CompanyId,DateTimeOffset CapturedAt,int OverdueInvoices,DateTimeOffset? OldestDueAt);
    private readonly CapabilityMemo capabilities=new(clock);
    private Task<bool> Capability(Guid tenant,string code,CancellationToken ct)=>capabilities.GetAsync(tenant,code,async()=>
    {
        try {await access!.RequireAsync(tenant,code,ct);return true;}
        catch(InsightsFailure error) when(error.Kind==InsightsFailureKind.Forbidden&&error.Code=="PACKAGE_CAPABILITY_DISABLED"){return false;}
    });
    public async Task<MemberAssessmentFacts> ReadAsync(Guid tenant,Guid company,bool financialRead,Guid correlation,CancellationToken ct,DateTimeOffset? windowEnd=null)
    {
        // A completed minute includes today's activity without inventing future measurements.
        var now=clock.GetUtcNow();
        var end=windowEnd??new DateTimeOffset(now.UtcTicks-now.UtcTicks%TimeSpan.TicksPerMinute,TimeSpan.Zero);var start=end.AddDays(-30);
        ReportingRules.Require(end<=now && end.Offset==TimeSpan.Zero,"INVALID_FILTER");
        string Path(string producer,DateTimeOffset? from=null)=>$"api/internal/insights/engagement-signals/{company:D}?tenantId={tenant:D}&start={Uri.EscapeDataString((from??start).ToString("O",CultureInfo.InvariantCulture))}&end={Uri.EscapeDataString(end.ToString("O",CultureInfo.InvariantCulture))}"+
            (producer=="company-membership-service"?"&expiringWithinDays=30":"");
        void Validate(Source source,DateTimeOffset? from=null)=>ReportingRules.Require(source.TenantId==tenant && source.CompanyId==company && source.WindowStart==(from??start) && source.WindowEnd==end
            && source.CapturedAt>=now.AddMinutes(-5) && source.CapturedAt<=clock.GetUtcNow().AddSeconds(30)
            && source.Signals is {Count:<=64} && source.Signals.Values.All(v=>v is >=0 and <=1000000 && v==decimal.Truncate(v)),"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
        var member=await owners.GetAsync<Source>("company-membership-service",tenant,Path("company-membership-service"),correlation,ct);Validate(member);
        ReportingRules.Require(member.MembershipId is {} id && id!=Guid.Empty && member.Renewal is not null && member.Availability is not null
            && member.MembershipPeriods is {Length:<=64} && member.MembershipPeriods.All(p=>p.Start>=start && p.End<=end && p.Start<p.End && p.PackageId!=Guid.Empty),"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
        var joined = member.JoinedAt;
        var beforeJoining = joined >= end;
        var from = !beforeJoining && joined > start ? joined!.Value : start;
        var periods=Uri.EscapeDataString(JsonSerializer.Serialize(member.MembershipPeriods,MemberAssessmentContract.Json));
        var communityTask=owners.GetAsync<Source>("community-event-service",tenant,Path("community-event-service",from)+$"&membershipId={member.MembershipId:D}&membershipPeriods={periods}",correlation,ct);
        var b2bTask=owners.GetAsync<Source>("b2b-networking-service",tenant,Path("b2b-networking-service",from),correlation,ct);
        async Task<Payment?> ReadPayment()
        {
            if(!financialRead)return null;
            try {
                var payment=await owners.GetAsync<Payment>("billing-payment-service",tenant,$"api/internal/insights/engagement-signals/{company:D}?tenantId={tenant:D}",correlation,ct);
                ReportingRules.Require(payment.TenantId==tenant && payment.CompanyId==company && payment.CapturedAt>=now.AddMinutes(-5)
                    && payment.CapturedAt<=clock.GetUtcNow().AddSeconds(30) && payment.OverdueInvoices is >=0 and <=1000000
                    && (payment.OverdueInvoices==0?payment.OldestDueAt is null:payment.OldestDueAt<payment.CapturedAt),"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
                return payment;
            } catch(InsightsFailure){return null;}
        }
        var paymentTask=ReadPayment();await Task.WhenAll(communityTask,b2bTask,paymentTask);
        var community=await communityTask;var b2b=await b2bTask;var payment=await paymentTask;Validate(community,from);Validate(b2b,from);
        ReportingRules.Require(b2b.Context is {} context && context.Industries is {Length:<=20} && context.Industries.All(x=>x is {Length:>0 and <=300})
            && context.CompanyName is null or {Length:<=300} && context.ActiveSellPosts>=0,"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
        var activities=new List<MemberActivity>();
        foreach(var code in MemberAssessmentContract.Codes)
        {
            var source=code is "EVENTS_ATTENDED" or "COMMUNITY_PARTICIPATIONS"?community:b2b;
            ReportingRules.Require(source.Signals.ContainsKey(code) && member.Availability!.ContainsKey(code),"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
            var count=source.Signals[code];decimal? opportunities=null;var applicable=member.Availability![code];
            if(source==community)
            {
                ReportingRules.Require(source.OpportunityCounts?.ContainsKey(code)==true && source.Availability?.ContainsKey(code)==true,"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
                opportunities=source.OpportunityCounts![code];
                ReportingRules.Require(opportunities>=count && opportunities<=1000000 && opportunities==decimal.Truncate(opportunities.Value)
                    && source.Availability![code]==(opportunities>0),"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
                applicable &= source.Availability![code];
            }
            activities.Add(beforeJoining ? new(code,0,null,false) : new(code,count,opportunities,count>0||applicable));
        }
        if(access is not null)
        {
            Task<bool> Enabled(string code)=>Capability(tenant,code,ct);
            var b2bAccess=Enabled("B2B_NETWORKING");var events=Enabled("EVENT_CREATION");var surveys=Enabled("SURVEYS");var votes=Enabled("VOTING");
            await Task.WhenAll(b2bAccess,events,surveys,votes);
            // Eligibility is evidence context, never a formula that assigns a score.
            activities=activities.Select(a=>a with {Available=a.Available && (a.Count>0 || (a.Code switch {
                "EVENTS_ATTENDED"=>events.Result,"COMMUNITY_PARTICIPATIONS"=>surveys.Result||votes.Result,_=>b2bAccess.Result}))}).ToList();
        }
        return new(tenant,company,member.MembershipId!.Value,b2b.Context!.CompanyName,b2b.Context.Industries,start,end,member.Renewal!.EndsAt,member.Renewal.Renewed,
            b2b.Context.ActiveSellPosts,financialRead,payment?.OverdueInvoices,payment?.OldestDueAt,activities,JoinedAt: joined);
    }
}
