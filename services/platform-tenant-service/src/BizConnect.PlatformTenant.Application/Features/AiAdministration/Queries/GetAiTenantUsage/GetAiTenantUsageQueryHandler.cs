using System.Diagnostics;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.Time;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiTenantUsage;
/// <summary>One page of activated associations with this month's AI use: member questions (Company) and analyses and
/// request outcomes (AI Service, one call for the whole page). A page is kept 60 seconds (<see cref="AiTenantUsagePageCache"/>).</summary>
public sealed class GetAiTenantUsageQueryHandler(ICurrentAccount account, ITenantStore tenants, IAiAdministrationClient ai,
    ITenantLiveUsageReader liveUsage, TimeProvider clock, ILogger<GetAiTenantUsageQueryHandler>? logger = null, AiTenantUsagePageCache? pages = null)
    : IRequestHandler<GetAiTenantUsageQuery, AiTenantUsagePage>
{
    public const int MaxPageSize = 50;
    /// <summary>Associations not activated yet have no AI use and are left out.</summary>
    public static readonly TenantStatus[] Activated = [TenantStatus.ACTIVE, TenantStatus.SUSPENDED, TenantStatus.CLOSING, TenantStatus.CLOSED];

    public async Task<AiTenantUsagePage> Handle(GetAiTenantUsageQuery request, CancellationToken ct)
    {
        if (!account.IsAuthenticated || !account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
        if (request.Page < 1 || request.PageSize is < 1 or > MaxPageSize)
            throw new ApplicationValidationException($"Page must be at least 1 and pageSize between 1 and {MaxPageSize}.");
        if (request.Search?.Length > 255)
            throw new ApplicationValidationException("Search is limited to 255 characters.");
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        if (pages is null)
            return await BuildAsync(request.Page, request.PageSize, search, request.Correlation, ct);
        // Shared by every Super Admin request for the page, so it is not tied to the first caller's cancellation.
        return await pages.GetOrBuildAsync($"{request.Page}|{request.PageSize}|{search}",
            () => BuildAsync(request.Page, request.PageSize, search, request.Correlation, CancellationToken.None));
    }

    private async Task<AiTenantUsagePage> BuildAsync(int page, int pageSize, string? search, string correlation, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var (start, end) = VietnamTime.Month(clock.GetUtcNow());
        var (items, total) = await tenants.GetListAsync(search, Activated, page, pageSize, ct);
        var listed = watch.ElapsedMilliseconds;
        var rows = new List<AiTenantUsageRow>(items.Count);
        if (items.Count > 0)
        {
            // AI (one call) and Company (one call per association) run at the same time.
            var usageTask = ai.SendAsync(AiAdminOperation.TenantsUsage, null, null,
                new AiTenantIds(items.Select(item => item.TenantId).ToArray()), correlation, ct);
            var questionsTask = Task.WhenAll(items.Select(item => QuestionsAsync(item.TenantId, ct)));
            var figures = ((AiTenantsUsage)await usageTask).Tenants.ToDictionary(row => row.TenantId);
            var questions = await questionsTask;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var figure = figures.GetValueOrDefault(item.TenantId) ?? new AiTenantMonthUsage(item.TenantId, 0, null, 0, 0);
                rows.Add(new(item.TenantId, item.TenantCode, item.LegalName, item.Status, questions[i],
                    figure.AnalysesUsed, figure.AnalysesLimit, figure.Succeeded, figure.Failed));
            }
        }
        logger?.LogInformation("AI tenant usage page built in {Elapsed} ms (associations {Listed} ms, {Count} rows)", watch.ElapsedMilliseconds, listed, items.Count);
        return new(rows, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize), start, end);
    }

    // An association whose Company data cannot be read (Company unavailable) shows no figure instead of failing the page.
    private async Task<long?> QuestionsAsync(Guid tenant, CancellationToken ct)
    {
        try { return (await liveUsage.ReadAsync(tenant, ct)).ChatQuestionsUsed; }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested) { return null; }
    }
}
