using BizConnect.B2BNetworking.Domain;
using System.Text.Json.Serialization;
namespace BizConnect.B2BNetworking.Application.BusinessNeeds;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MeasurementUnitInput(string Name, bool IsActive = true, long? ExpectedVersion = null);
public interface IMeasurementUnitRepository
{
    Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct);
    Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct);
    Task DeleteAsync(Guid id, long version, CancellationToken ct);
}
public sealed class MeasurementUnitCatalog(IMeasurementUnitRepository repository, ICurrentActor actor, IClock clock)
{
    private void Admin()
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (actor.Role != "SUPER_ADMIN" || actor.ScopeType != "PLATFORM") throw new RequestFailure(403, "MEASUREMENT_UNIT_ADMIN_REQUIRED");
    }
    public Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, bool admin, CancellationToken ct)
    {
        if (admin) Admin(); else if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        _ = new Pagination(page, pageSize);
        if (search?.Length > 200) throw new RequestFailure(400, "INVALID_SEARCH");
        return repository.ListAsync(search, admin ? active : true, page, pageSize, ct);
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
