using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using System.Text.Json.Serialization;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
/// <param name="BaseUnitId">Standard conversion: the base unit (itself without a base); set together with <paramref name="FactorToBase"/>.</param>
/// <param name="FactorToBase">How many base units one unit equals, e.g. tấn = 1000 kg.</param>
public sealed record MeasurementUnitInput(string Name, bool IsActive = true, long? ExpectedVersion = null,
    Guid? BaseUnitId = null, decimal? FactorToBase = null);

/// <param name="IsStandard">The unit has a standard conversion or is the base of one; packaging cannot be declared for it.</param>
public sealed record MeasurementUnitItem(Guid MeasurementUnitId, string Code, string Name, bool IsActive,
    long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    Guid? BaseUnitId = null, string? BaseUnitName = null, decimal? FactorToBase = null, bool IsStandard = false)
{
    public static MeasurementUnitItem From(MeasurementUnit x, IReadOnlySet<Guid>? baseUnitIds = null) => new(x.MeasurementUnitId, x.Code, x.Name, x.IsActive,
        x.Version, x.CreatedAt, x.UpdatedAt, x.BaseUnitId, x.BaseUnit?.Name, x.FactorToBase,
        x.BaseUnitId.HasValue || baseUnitIds?.Contains(x.MeasurementUnitId) == true);
}

public interface IMeasurementUnitStore
{
    Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct);
    Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct);
    Task DeleteAsync(Guid id, long version, CancellationToken ct);
    /// <summary>Units that are the base of at least one standard conversion.</summary>
    Task<IReadOnlySet<Guid>> BaseUnitIdsAsync(CancellationToken ct);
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
