using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;
[ApiController, Authorize, Route("api/admin/measurement-units")]
public sealed class MeasurementUnitsAdminController(MeasurementUnitCatalog catalog) : ControllerBase
{
    [HttpGet] public Task<PagedResult<MeasurementUnitItem>> List(CancellationToken ct, string? search = null, bool? active = null, int page = 1, int pageSize = 20) => catalog.ListAsync(search, active, page, pageSize, true, ct);
    [HttpPost] public async Task<ActionResult<MeasurementUnit>> Create(MeasurementUnitInput input, CancellationToken ct) => StatusCode(201, await catalog.SaveAsync(null, input, ct));
    [HttpPut("{id:guid}")] public Task<MeasurementUnit> Update(Guid id, MeasurementUnitInput input, CancellationToken ct) => catalog.SaveAsync(id, input, ct);
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, [FromQuery] long? expectedVersion, CancellationToken ct) { if (expectedVersion is null) throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT"); await catalog.DeleteAsync(id, expectedVersion.Value, ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/measurement-units")]
public sealed class MeasurementUnitsController(MeasurementUnitCatalog catalog) : ControllerBase
{
    [HttpGet] public Task<PagedResult<MeasurementUnitItem>> List(CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) => catalog.ListAsync(search, true, page, pageSize, false, ct);
}
