
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelOwnAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.DeleteAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAssociationLegalDocument;

using BizConnect.PlatformTenant.API.Authentication;

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.Documents;
namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Legal dossier of an operating (or suspended) association: reverification, and the documents it has sent.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/legal-verification")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantLegalVerificationController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<AssociationLegalView> Get(Guid tenantId, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: false), ct);
        return await mediator.Send(new GetAssociationLegalQuery(tenantId), ct);
    }

    [HttpPost("documents"), RequestSizeLimit(5_400_000)]
    public async Task<AssociationLegalView> Upload(Guid tenantId, [FromForm] Guid? verificationId, [FromForm] long? version, [FromForm] string documentType, IFormFile file, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new UploadAssociationLegalDocumentCommand(tenantId, verificationId, version, documentType, file.FileName, file.ContentType, await LegalFiles.ReadAsync(file, ct)), ct);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public async Task<AssociationLegalView> Delete(Guid tenantId, Guid documentId, [FromBody] AssociationVerificationVersion input, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new DeleteAssociationLegalDocumentCommand(tenantId, documentId, input.Version), ct);
    }

    [HttpPost("submit")]
    public async Task<AssociationLegalView> Submit(Guid tenantId, AssociationLegalSubmission input, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new SubmitAssociationLegalCommand(tenantId, input.VerificationId, input.Version, input.TaxId), ct);
    }

    /// <summary>Cancels the optional documents the association added on its own, before the platform decides.</summary>
    [HttpPost("cancel")]
    public async Task<AssociationLegalView> Cancel(Guid tenantId, AssociationLegalCancellation input, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new CancelOwnAssociationLegalCommand(tenantId, input.VerificationId, input.Version), ct);
    }

    [ProtectedDocumentPages]
    [HttpGet("documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid documentId, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: false), ct);
        return LegalFiles.Preview(this, await mediator.Send(new ReadAssociationLegalDocumentQuery(tenantId, documentId), ct));
    }
}
