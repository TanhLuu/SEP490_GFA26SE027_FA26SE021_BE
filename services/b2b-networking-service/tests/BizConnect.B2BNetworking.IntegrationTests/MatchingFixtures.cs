using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MatchingTestState
{
    public List<MatchingContext> Captured { get; } = [];
    public Func<MatchingContext, Task>? OnCall { get; set; }
    public Func<MatchingContext, AiMatchingResult>? Result { get; set; }
    public bool Fail { get; set; }
    public bool WaitForCancellation { get; set; }
    public bool CancellationObserved { get; set; }
    public TaskCompletionSource CancellationSignal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}
public sealed class TestMatchingAiClient(B2BNetworkingDbContext db, MatchingTestState state) : IB2BMatchingAiClient
{
    public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct) => CallAsync(context, ct);
    public Task<AiMatchingResult> RecommendCompaniesForOpportunityAsync(MatchingContext context, CancellationToken ct) => CallAsync(context, ct);
    private async Task<AiMatchingResult> CallAsync(MatchingContext context, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null || db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("AI called inside transaction/with local changes.");
        state.Captured.Add(context);
        if (state.Fail) throw new InvalidOperationException("private-upstream-stack-secret");
        if (state.WaitForCancellation)
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { state.CancellationObserved = true; state.CancellationSignal.TrySetResult(); throw; }
        }
        if (state.OnCall is not null) await state.OnCall(context);
        return state.Result?.Invoke(context) ?? new(context.TenantId, context.Subject.SubjectType, context.Subject.SubjectId,
            context.Candidates.Reverse().Take(context.TopK).Select((c, i) => new AiCompanyRecommendation(c.CompanyId, i + 1, 10 - i,
                MatchedPostId: c.Posts![0].BusinessNeedId, MatchedPostVersion: c.Posts[0].SourceVersion)).ToArray());
    }
}
