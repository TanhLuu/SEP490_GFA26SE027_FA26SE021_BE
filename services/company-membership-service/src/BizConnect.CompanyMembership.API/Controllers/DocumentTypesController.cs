using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
using MediatR;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DocumentTypesController(MediatR.ISender catalog) : ControllerBase
{
    [HttpGet("api/admin/registration-document-types")]
    public Task<MembershipPage<RegistrationDocumentTypeView>> List(CancellationToken ct, [FromQuery] string? search = null, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? audience = null) => catalog.Send(new BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList.DocumentTypeListQuery(search, status, page, pageSize, audience), ct);
    /// <summary>Types an association attaches to its legal dossier; Platform &amp; Tenant reads it with the caller's token.</summary>
    [HttpGet("api/association-document-types")]
    public Task<IReadOnlyList<AssociationDocumentType>> AssociationTypes(CancellationToken ct) => catalog.Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes.DocumentTypeAssociationTypesCommand(), ct);
    [HttpPost("api/admin/registration-document-types")]
    public async Task<IActionResult> Create(DocumentTypeInput input, CancellationToken ct) => StatusCode(201, await catalog.Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave.DocumentTypeSaveCommand(null, input), ct));
    [HttpPut("api/admin/registration-document-types/{id:guid}")]
    public Task<RegistrationDocumentTypeView> Update(Guid id, DocumentTypeInput input, CancellationToken ct) => catalog.Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave.DocumentTypeSaveCommand(id, input), ct);
    [HttpDelete("api/admin/registration-document-types/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromBody] VersionCommand input, CancellationToken ct)
    {
        await catalog.Send(new BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete.DocumentTypeDeleteCommand(id, input), ct);
        return NoContent();
    }
}
