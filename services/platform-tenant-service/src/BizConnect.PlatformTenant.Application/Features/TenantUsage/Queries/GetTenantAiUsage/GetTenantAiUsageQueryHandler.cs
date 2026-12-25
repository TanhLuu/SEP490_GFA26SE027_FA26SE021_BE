using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.Time;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantUsage.Queries.GetTenantAiUsage;
/// <summary>Member questions (Company) and AI explanations (AI Service) an association used this month.</summary>
public sealed class GetTenantAiUsageQueryHandler(ITenantAccessAuthorizer access, ITenantLiveUsageReader usage, TimeProvider clock)
    : IRequestHandler<GetTenantAiUsageQuery, TenantAiUsageResponse>
{
    public async Task<TenantAiUsageResponse> Handle(GetTenantAiUsageQuery request, CancellationToken ct)
    {
        access.EnsureTenantAccess(request.TenantId, TenantPermissions.UsageRead);
        var (start, end) = VietnamTime.Month(clock.GetUtcNow());
        var questions = ReadAsync(() => usage.ReadAsync(request.TenantId, ct), ct);
        var analyses = ReadAsync(() => usage.AnalysesAsync(request.TenantId, ct), ct);
        await Task.WhenAll(questions, analyses);
        return new(request.TenantId, questions.Result?.ChatQuestionsUsed, analyses.Result?.AnalysesUsed,
            analyses.Result?.AnalysesLimit, start, end);
    }

    // One service being unavailable must not hide the figure of the other.
    private static async Task<T?> ReadAsync<T>(Func<Task<T>> read, CancellationToken ct) where T : class
    {
        try { return await read(); }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested) { return null; }
    }
}
