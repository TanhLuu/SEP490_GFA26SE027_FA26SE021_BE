using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed record AiCandidateSyncEntry(Guid CompanyId, string ProjectedVersion, DateTimeOffset ProjectedAt);

/// <summary>What this service last projected to the AI Service for each association member.</summary>
public interface IAiCandidateSyncStore
{
    Task<IReadOnlyDictionary<Guid, AiCandidateSyncEntry>> LoadAsync(Guid tenant, CancellationToken ct);
    Task SaveAsync(Guid tenant, IReadOnlyCollection<AiCandidateSyncEntry> projected, IReadOnlyCollection<Guid> removed, CancellationToken ct);
}

/// <summary>Uses its own DbContext so the caller's unit of work and change tracker are never touched.</summary>
public sealed class DbAiCandidateSyncStore(IServiceScopeFactory scopes) : IAiCandidateSyncStore
{
    public async Task<IReadOnlyDictionary<Guid, AiCandidateSyncEntry>> LoadAsync(Guid tenant, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        return (await db.AiCandidateSync.AsNoTracking().Where(x => x.TenantId == tenant).ToListAsync(ct))
            .ToDictionary(x => x.CompanyId, x => new AiCandidateSyncEntry(x.CompanyId, x.ProjectedVersion, x.ProjectedAt));
    }

    public async Task SaveAsync(Guid tenant, IReadOnlyCollection<AiCandidateSyncEntry> projected, IReadOnlyCollection<Guid> removed, CancellationToken ct)
    {
        if (projected.Count == 0 && removed.Count == 0) return;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        if (removed.Count > 0)
            await db.AiCandidateSync.Where(x => x.TenantId == tenant && removed.Contains(x.CompanyId)).ExecuteDeleteAsync(ct);
        foreach (var batch in projected.Chunk(500))
        {
            var ids = batch.Select(x => x.CompanyId).ToArray();
            var stored = await db.AiCandidateSync.Where(x => x.TenantId == tenant && ids.Contains(x.CompanyId)).ToDictionaryAsync(x => x.CompanyId, ct);
            foreach (var entry in batch)
            {
                if (!stored.TryGetValue(entry.CompanyId, out var row))
                    db.AiCandidateSync.Add(row = new AiCandidateSync { TenantId = tenant, CompanyId = entry.CompanyId });
                row.ProjectedVersion = entry.ProjectedVersion; row.ProjectedAt = entry.ProjectedAt;
            }
            // A concurrent sync of the same tenant may win; AI projection is idempotent and the next sync converges.
            try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { }
            db.ChangeTracker.Clear();
        }
    }
}
