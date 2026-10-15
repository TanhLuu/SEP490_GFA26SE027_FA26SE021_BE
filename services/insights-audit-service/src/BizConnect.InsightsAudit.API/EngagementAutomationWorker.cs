using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
namespace BizConnect.InsightsAudit.API;
/// <summary>Runs scheduled engagement-risk analysis. Per-association policy decides whether and how often a member
/// is re-analyzed; these host settings only pace and bound the work of one instance.</summary>
public sealed class EngagementAutomationWorker(IServiceScopeFactory scopes,IConfiguration config,ILogger<EngagementAutomationWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if(!config.GetValue("EngagementAutomation:Enabled",true))return;
        var tick=TimeSpan.FromMinutes(Math.Clamp(config.GetValue("EngagementAutomation:TickMinutes",15),1,1440));
        var max=Math.Clamp(config.GetValue("EngagementAutomation:MaxAnalysesPerCycle",200),1,10000);
        var page=Math.Clamp(config.GetValue("EngagementAutomation:PageSize",200),1,500);
        using var timer=new PeriodicTimer(tick);
        do {
            try {
                using var scope=scopes.CreateScope();
                var result=await scope.ServiceProvider.GetRequiredService<EngagementAutomation>().RunCycleAsync(max,page,ct);
                if(result.Analyzed+result.Failed>0)log.LogInformation("Engagement automation analyzed {Analyzed} of {Members} active members ({Failed} failed, truncated: {Truncated}).",result.Analyzed,result.Members,result.Failed,result.Truncated);
            }
            catch(OperationCanceledException)when(ct.IsCancellationRequested){return;}
            catch(Exception error)when(error is InsightsFailure or HttpRequestException){log.LogWarning("Engagement automation could not complete its cycle.");}
        } while(await timer.WaitForNextTickAsync(ct));
    }
}
