using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeTenantReadStore : ITenantStore
{
    public Task<IReadOnlyList<Guid>> SearchIdsAsync(string search, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(Tenants.Where(t => t.LegalName.Contains(search)).Select(t => t.TenantId).ToArray());
    public List<Tenant> Tenants { get; } = [TestData.Tenant()];
    public int Reads { get; private set; }
    public Task<IReadOnlyList<TenantNameResponse>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult<IReadOnlyList<TenantNameResponse>>(Tenants.Where(t => ids.Contains(t.TenantId))
            .Select(t => new TenantNameResponse(t.TenantId, t.Profile?.DisplayName ?? t.LegalName)).ToArray());
    }
    public Task<TenantReadResult?> GetDetailsAsync(Guid id, CancellationToken ct)
    {
        Reads++;
        var row = Tenants.SingleOrDefault(t => t.TenantId == id);
        return Task.FromResult(row is null ? null : new TenantReadResult(row, null));
    }
    public Task<(IReadOnlyList<TenantListItem> Items, int TotalCount)> GetListAsync(string? search, IReadOnlyCollection<TenantStatus> statuses, int page, int size, CancellationToken ct)
    {
        Reads++;
        var rows = Tenants.Where(t => statuses.Contains(t.Status)).Where(t => string.IsNullOrEmpty(search) || t.LegalName.Contains(search) || t.TenantCode.Contains(search)).OrderBy(t => t.TenantId).ToArray();
        return Task.FromResult<(IReadOnlyList<TenantListItem>, int)>((rows.Skip((page - 1) * size).Take(size)
            .Select(t => new TenantListItem(t.TenantId, t.TenantCode, t.LegalName, t.Status)).ToArray(), rows.Length));
    }
    public Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(TenantStatus? status, int page, int size, CancellationToken ct)
    {
        Reads++;
        var rows = Tenants.Where(t => status is null || t.Status == status).OrderBy(t => t.TenantId).ToArray();
        return Task.FromResult<(IReadOnlyList<TenantReadResult>, int)>((rows.Skip((page - 1) * size).Take(size).Select(t => new TenantReadResult(t, null)).ToArray(), rows.Length));
    }
}

public sealed class FakeAiAdministration : IAiAdministrationClient, IAiAdministrationDeletionGuard, ITenantLiveUsageReader
{
    public object Result { get; set; } = new { Accepted = true };
    public Dictionary<AiAdminOperation, object> Results { get; } = [];
    public Exception? Failure { get; set; }
    public bool Referenced { get; set; }
    public long ChatQuestions { get; set; } = 7;
    public List<(AiAdminOperation Operation, string? Code, Guid? Tenant, object? Body, string Correlation)> Calls { get; } = [];
    public Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
    {
        Calls.Add((operation, code, tenant, body, correlation));
        if (Failure is not null) throw Failure;
        return Task.FromResult(Results.GetValueOrDefault(operation, Result));
    }
    public Task<bool> IsReferencedAsync(string provider, string? model, CancellationToken ct) => Task.FromResult(Referenced);
    /// <summary>Associations whose Company usage cannot be read.</summary>
    public HashSet<Guid> UnreadableUsage { get; } = [];
    public Task<TenantLiveUsage> ReadAsync(Guid tenant, CancellationToken ct) => UnreadableUsage.Contains(tenant)
        ? Task.FromException<TenantLiveUsage>(new AiAdministrationFailure(503, "AI_USAGE_UNAVAILABLE"))
        : Task.FromResult(new TenantLiveUsage(tenant, 3, 0, ChatQuestions, TestData.Now, TestData.Now.AddMonths(1), TestData.Now));
    public Task<AiTenantUsage> AnalysesAsync(Guid tenant, CancellationToken ct) => Task.FromResult(new AiTenantUsage(tenant, TestData.Now, TestData.Now.AddMonths(1), 2, 10, 8, 2, 0));
}
