using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.SaveMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;
[ApiController, Authorize, Route("api/admin/measurement-units")]
public sealed class MeasurementUnitsAdminController(ISender mediator) : ControllerBase
{
    [HttpGet] public Task<PagedResult<MeasurementUnitItem>> List(CancellationToken ct, string? search = null, bool? active = null, int page = 1, int pageSize = 20) => mediator.Send(new ListMeasurementUnitsQuery(search, active, page, pageSize, true), ct);
    [HttpPost] public async Task<ActionResult<MeasurementUnitItem>> Create(MeasurementUnitInput input, CancellationToken ct) => StatusCode(201, await mediator.Send(new SaveMeasurementUnitCommand(null, input), ct));
    [HttpPut("{id:guid}")] public Task<MeasurementUnitItem> Update(Guid id, MeasurementUnitInput input, CancellationToken ct) => mediator.Send(new SaveMeasurementUnitCommand(id, input), ct);
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, [FromQuery] long? expectedVersion, CancellationToken ct) { if (expectedVersion is null) throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT"); await mediator.Send(new DeleteMeasurementUnitCommand(id, expectedVersion.Value), ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/measurement-units")]
public sealed class MeasurementUnitsController(ISender mediator) : ControllerBase
{
    [HttpGet] public Task<PagedResult<MeasurementUnitItem>> List(CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) => mediator.Send(new ListMeasurementUnitsQuery(search, true, page, pageSize, false), ct);
}
