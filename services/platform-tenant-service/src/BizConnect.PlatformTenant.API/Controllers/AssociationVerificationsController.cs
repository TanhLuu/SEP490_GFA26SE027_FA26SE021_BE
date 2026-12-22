
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;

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
/// <summary>Legal dossier of an association being set up, sent by its assigned administrator before the first plan.</summary>
[ApiController]
[Route("api/association-registrations/{registrationId:guid}/legal-verification")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OnboardingLegalVerificationController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<AssociationLegalView> Get(Guid registrationId, CancellationToken ct) => await mediator.Send(new GetAssociationLegalQuery(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct)), ct);
    [HttpPost("documents"), RequestSizeLimit(5_400_000)]
    public async Task<AssociationLegalView> Upload(Guid registrationId, [FromForm] Guid? verificationId, [FromForm] long? version, [FromForm] string documentType, IFormFile file, CancellationToken ct)
    {
        var tenantId = await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct);
        return await mediator.Send(new UploadAssociationLegalDocumentCommand(tenantId, verificationId, version, documentType, file.FileName, file.ContentType, await LegalFiles.ReadAsync(file, ct)), ct);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public async Task<AssociationLegalView> Delete(Guid registrationId, Guid documentId, [FromBody] AssociationVerificationVersion input, CancellationToken ct) => await mediator.Send(new DeleteAssociationLegalDocumentCommand(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct), documentId, input.Version), ct);
    [HttpPost("submit")]
    public async Task<AssociationLegalView> Submit(Guid registrationId, AssociationLegalSubmission input, CancellationToken ct) => await mediator.Send(new SubmitAssociationLegalCommand(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct), input.VerificationId, input.Version, input.TaxId), ct);
    [ProtectedDocumentPages]
    [HttpGet("documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid registrationId, Guid documentId, CancellationToken ct) => LegalFiles.Preview(this, await mediator.Send(new ReadAssociationLegalDocumentQuery(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct), documentId), ct));
}
