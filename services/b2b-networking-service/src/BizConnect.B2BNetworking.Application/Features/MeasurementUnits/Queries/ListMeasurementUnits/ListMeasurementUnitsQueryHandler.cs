using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;

public sealed class ListMeasurementUnitsQueryHandler(IMeasurementUnitStore repository, ICurrentActor actor, BizConnect.Caching.IReadCache? cache = null)
    : IRequestHandler<ListMeasurementUnitsQuery, PagedResult<MeasurementUnitItem>>
{
    public Task<PagedResult<MeasurementUnitItem>> Handle(ListMeasurementUnitsQuery q, CancellationToken ct)
    {
        if (q.Admin) MeasurementUnitAccess.RequireAdmin(actor);
        else if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        _ = new Pagination(q.Page, q.PageSize);
        if (q.Search?.Length > 200) throw new RequestFailure(400, "INVALID_SEARCH");
        var requiredActive = q.Admin ? q.Active : true;
        async Task<PagedResult<MeasurementUnitItem>> Source(CancellationToken token)
        {
            var result = await repository.ListAsync(q.Search, requiredActive, q.Page, q.PageSize, token);
            var bases = await repository.BaseUnitIdsAsync(token);
            return new(result.Items.Select(x => MeasurementUnitItem.From(x, bases)).ToArray(), result.Page, result.PageSize, result.TotalCount);
        }
        return cache is null ? Source(ct)
            : cache.ReadAsync("platform", "measurement-units", new { search = q.Search, active = requiredActive, page = q.Page, pageSize = q.PageSize }, 120,
                Source, ct);
    }
}
