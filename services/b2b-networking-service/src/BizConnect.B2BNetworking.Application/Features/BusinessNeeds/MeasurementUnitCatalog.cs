using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;
using System.Text.Json.Serialization;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MeasurementUnitInput(string Name, bool IsActive = true, long? ExpectedVersion = null);
public sealed record MeasurementUnitItem(Guid MeasurementUnitId, string Code, string Name, bool IsActive,
    long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public interface IMeasurementUnitStore
{
    Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct);
    Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct);
    Task DeleteAsync(Guid id, long version, CancellationToken ct);
}
public sealed class MeasurementUnitCatalog(IMeasurementUnitStore repository, ICurrentActor actor, IClock clock, BizConnect.Caching.IReadCache? cache = null)
{
    private void Admin()
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (actor.Role != "SUPER_ADMIN" || actor.ScopeType != "PLATFORM") throw new RequestFailure(403, "MEASUREMENT_UNIT_ADMIN_REQUIRED");
    }
    public Task<PagedResult<MeasurementUnitItem>> ListAsync(string? search, bool? active, int page, int pageSize, bool admin, CancellationToken ct)
    {
        if (admin) Admin(); else if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        _ = new Pagination(page, pageSize);
        if (search?.Length > 200) throw new RequestFailure(400, "INVALID_SEARCH");
        var requiredActive = admin ? active : true;
        async Task<PagedResult<MeasurementUnitItem>> Source(CancellationToken token)
        {
            var result = await repository.ListAsync(search, requiredActive, page, pageSize, token);
            return new(result.Items.Select(x => new MeasurementUnitItem(x.MeasurementUnitId, x.Code, x.Name,
                x.IsActive, x.Version, x.CreatedAt, x.UpdatedAt)).ToArray(), result.Page, result.PageSize, result.TotalCount);
        }
        return cache is null ? Source(ct)
            : cache.ReadAsync("platform", "measurement-units", new { search, active = requiredActive, page, pageSize }, 120,
                Source, ct);
    }
    public Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, CancellationToken ct)
    {
        Admin();
        if (input.Name is null || id.HasValue && input.ExpectedVersion is null or < 0) throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT");
        return BusinessNeedExecution.RunAsync(() => repository.SaveAsync(id, input, clock.UtcNow, ct));
    }
    public async Task DeleteAsync(Guid id, long version, CancellationToken ct)
    { Admin(); if (version < 0) throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT"); await repository.DeleteAsync(id, version, ct); }
}
