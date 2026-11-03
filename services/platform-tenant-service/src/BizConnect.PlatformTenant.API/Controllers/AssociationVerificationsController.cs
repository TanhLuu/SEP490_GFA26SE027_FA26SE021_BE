using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.DeleteAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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
    public async Task<AssociationLegalView> Upload(Guid registrationId, [FromForm] long? version, [FromForm] string documentType, IFormFile file, CancellationToken ct)
    {
        var tenantId = await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct);
        return await mediator.Send(new UploadAssociationLegalDocumentCommand(tenantId, version, documentType, file.FileName, file.ContentType, await LegalFiles.ReadAsync(file, ct)), ct);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public async Task<AssociationLegalView> Delete(Guid registrationId, Guid documentId, [FromBody] AssociationVerificationVersion input, CancellationToken ct) => await mediator.Send(new DeleteAssociationLegalDocumentCommand(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct), documentId, input.Version), ct);
    [HttpPost("submit")]
    public async Task<AssociationLegalView> Submit(Guid registrationId, AssociationVerificationVersion input, CancellationToken ct) => await mediator.Send(new SubmitAssociationLegalCommand(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct), input.Version), ct);
    [HttpGet("documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid registrationId, Guid documentId, CancellationToken ct) => LegalFiles.Preview(this, await mediator.Send(new ReadAssociationLegalDocumentQuery(await mediator.Send(new GetOnboardingLegalTenantQuery(registrationId), ct), documentId), ct));
}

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
    public async Task<AssociationLegalView> Upload(Guid tenantId, [FromForm] long? version, [FromForm] string documentType, IFormFile file, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new UploadAssociationLegalDocumentCommand(tenantId, version, documentType, file.FileName, file.ContentType, await LegalFiles.ReadAsync(file, ct)), ct);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public async Task<AssociationLegalView> Delete(Guid tenantId, Guid documentId, [FromBody] AssociationVerificationVersion input, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new DeleteAssociationLegalDocumentCommand(tenantId, documentId, input.Version), ct);
    }

    [HttpPost("submit")]
    public async Task<AssociationLegalView> Submit(Guid tenantId, AssociationVerificationVersion input, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: true), ct);
        return await mediator.Send(new SubmitAssociationLegalCommand(tenantId, input.Version), ct);
    }

    [HttpGet("documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid documentId, CancellationToken ct)
    {
        await mediator.Send(new CheckAssociationLegalAccessCommand(tenantId, write: false), ct);
        return LegalFiles.Preview(this, await mediator.Send(new ReadAssociationLegalDocumentQuery(tenantId, documentId), ct));
    }
}

/// <summary>The platform's review of association legal dossiers (Super Admin).</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAssociationVerificationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("api/admin/association-verifications")]
    public async Task<IReadOnlyList<AssociationVerificationQueueItem>> Queue([FromQuery] string? status, CancellationToken ct) => await mediator.Send(new ListAssociationLegalQueueQuery(status), ct);
    [HttpGet("api/admin/tenants/{tenantId:guid}/legal-verification")]
    public async Task<AssociationLegalView> Get(Guid tenantId, CancellationToken ct) => await mediator.Send(new GetAdminAssociationLegalQuery(tenantId), ct);
    [HttpGet("api/admin/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid documentId, CancellationToken ct) => LegalFiles.Preview(this, await mediator.Send(new ReadAdminAssociationLegalDocumentQuery(tenantId, documentId), ct));
    [HttpPost("api/admin/tenants/{tenantId:guid}/legal-verification/reverification")]
    public async Task<AssociationLegalView> Reverify(Guid tenantId, AssociationReverificationRequest input, CancellationToken ct) => await mediator.Send(new OpenAssociationReverificationCommand(tenantId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/approve")]
    public async Task<AssociationLegalView> Approve(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new ApproveAssociationLegalCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/reject")]
    public async Task<AssociationLegalView> Reject(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new RejectAssociationLegalCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/request-more-info")]
    public async Task<AssociationLegalView> MoreInfo(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new RequestAssociationLegalInformationCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/cancel")]
    public async Task<AssociationLegalView> Cancel(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new CancelAssociationLegalCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/suspend")]
    public async Task<AssociationLegalView> Suspend(Guid verificationId, AssociationVerificationVersion input, CancellationToken ct) => await mediator.Send(new SuspendOverdueAssociationLegalCommand(verificationId, input), ct);
}

/// <summary>Anonymous badge on an association's public pages: verified or not, and since when (no documents or reasons).</summary>
[ApiController]
[Route("api/public/associations/{tenantId:guid}/legal-badge")]
[AllowAnonymous]
[ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
public sealed class PublicAssociationLegalBadgeController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<AssociationLegalBadge> Get(Guid tenantId, CancellationToken ct) => await mediator.Send(new GetAssociationLegalBadgeQuery(tenantId), ct);
}

public static class LegalFiles
{
    public static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is < 1 or > AssociationVerificationRules.MaximumFileBytes)
            throw new ApplicationValidationException("A document must be a file of at most 5 MB.", "LEGAL_DOCUMENT_INVALID");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return stream.ToArray();
    }

    /// <summary>Inline preview in a sandbox (only PDF and images are ever stored).</summary>
    public static IActionResult Preview(ControllerBase controller, AssociationVerificationFile file)
    {
        var headers = controller.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        headers.ContentDisposition = "inline";
        headers.CacheControl = "no-store";
        return controller.File(file.Content, file.ContentType);
    }
}
