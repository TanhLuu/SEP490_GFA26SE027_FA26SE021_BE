using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;

public sealed class DeleteMeasurementUnitCommandHandler(IMeasurementUnitStore repository, ICurrentActor actor, IAdminActivityLog? activity = null)
    : IRequestHandler<DeleteMeasurementUnitCommand>
{
    public async Task Handle(DeleteMeasurementUnitCommand r, CancellationToken ct)
    {
        MeasurementUnitAccess.RequireAdmin(actor);
        if (r.ExpectedVersion < 0) throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT");
        await repository.DeleteAsync(r.Id, r.ExpectedVersion, ct);
        if (activity is not null) await activity.RecordAsync("MeasurementUnit_DELETED", "MeasurementUnit", r.Id, null, ct);
    }
}
