using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DocumentTypesController(DocumentTypeCatalogService catalog) : ControllerBase
{
    [HttpGet("api/admin/registration-document-types")]
    public Task<MembershipPage<RegistrationDocumentType>> List(CancellationToken ct, [FromQuery] string? search = null,
        [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? audience = null) =>
        catalog.ListAsync(search, status, page, pageSize, ct, audience);
    /// <summary>Types an association attaches to its legal dossier; Platform &amp; Tenant reads it with the caller's token.</summary>
    [HttpGet("api/association-document-types")]
    public Task<IReadOnlyList<AssociationDocumentType>> AssociationTypes(CancellationToken ct) => catalog.AssociationTypesAsync(ct);
    [HttpPost("api/admin/registration-document-types")]
    public async Task<IActionResult> Create(DocumentTypeInput input, CancellationToken ct) => StatusCode(201, await catalog.SaveAsync(null, input, ct));
    [HttpPut("api/admin/registration-document-types/{id:guid}")]
    public Task<RegistrationDocumentType> Update(Guid id, DocumentTypeInput input, CancellationToken ct) => catalog.SaveAsync(id, input, ct);
    [HttpDelete("api/admin/registration-document-types/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromBody] VersionCommand input, CancellationToken ct)
    { await catalog.DeleteAsync(id, input, ct); return NoContent(); }
}
