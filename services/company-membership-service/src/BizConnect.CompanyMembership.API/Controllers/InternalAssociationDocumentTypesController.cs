using BizConnect.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
using MediatR;
namespace BizConnect.CompanyMembership.API.Controllers;
/// <summary>
/// The association document catalog for Platform &amp; Tenant's own background checks, which run without a signed-in
/// person: the same list as <c>api/association-document-types</c>, behind Platform's machine credential for one association.
/// </summary>
[ApiController, Route("api/internal/association-document-types/{tenantId:guid}")]
[Authorize(AuthenticationSchemes = InternalTenantUsageController.PlatformReadScheme)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalAssociationDocumentTypesController(MediatR.ISender catalog) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AssociationDocumentType>> List(Guid tenantId, CancellationToken ct)
    {
        Rules.Require(User.FindFirst("platform.tenant")?.Value == tenantId.ToString("D"), 403, "TENANT_SCOPE_MISMATCH");
        return catalog.Send(new DocumentTypeAssociationTypesCommand(), ct);
    }
}
