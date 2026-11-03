using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using System.Text.Json.Serialization;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MeasurementUnitInput(string Name, bool IsActive = true, long? ExpectedVersion = null);

public sealed record MeasurementUnitItem(Guid MeasurementUnitId, string Code, string Name, bool IsActive,
    long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static MeasurementUnitItem From(MeasurementUnit x) => new(x.MeasurementUnitId, x.Code, x.Name, x.IsActive, x.Version, x.CreatedAt, x.UpdatedAt);
}

public interface IMeasurementUnitStore
{
    Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct);
    Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct);
    Task DeleteAsync(Guid id, long version, CancellationToken ct);
}

/// <summary>Only a platform Super Admin maintains the shared unit catalog.</summary>
public static class MeasurementUnitAccess
{
    public static void RequireAdmin(ICurrentActor actor)
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (actor.Role != "SUPER_ADMIN" || actor.ScopeType != "PLATFORM") throw new RequestFailure(403, "MEASUREMENT_UNIT_ADMIN_REQUIRED");
    }
}
