using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.SaveMeasurementUnit;

public sealed class SaveMeasurementUnitCommandHandler(IMeasurementUnitStore repository, ICurrentActor actor, IClock clock,
    IAdminActivityLog? activity = null)
    : IRequestHandler<SaveMeasurementUnitCommand, MeasurementUnitItem>
{
    public async Task<MeasurementUnitItem> Handle(SaveMeasurementUnitCommand r, CancellationToken ct)
    {
        MeasurementUnitAccess.RequireAdmin(actor);
        if (r.Input.Name is null || r.Id.HasValue && r.Input.ExpectedVersion is null or < 0) throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT");
        var unit = await BusinessNeedExecution.RunAsync(() => repository.SaveAsync(r.Id, r.Input, clock.UtcNow, ct));
        if (activity is not null)
            await activity.RecordAsync(r.Id is null ? "MeasurementUnit_CREATED" : "MeasurementUnit_UPDATED", "MeasurementUnit", unit.MeasurementUnitId, null, ct);
        return MeasurementUnitItem.From(unit, await repository.BaseUnitIdsAsync(ct));
    }
}
