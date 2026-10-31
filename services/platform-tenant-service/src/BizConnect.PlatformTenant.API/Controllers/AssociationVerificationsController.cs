using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Legal dossier of an association being set up, sent by its assigned administrator before the first plan.</summary>
[ApiController]
[Route("api/association-registrations/{registrationId:guid}/legal-verification")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OnboardingLegalVerificationController(AssociationVerificationService service) : ControllerBase
{
    [HttpGet]
    public async Task<AssociationLegalView> Get(Guid registrationId, CancellationToken ct) =>
        await service.GetAsync(await service.OnboardingTenantAsync(registrationId, ct), ct);

    [HttpPost("documents"), RequestSizeLimit(5_400_000)]
    public async Task<AssociationLegalView> Upload(Guid registrationId, [FromForm] long? version, [FromForm] string documentType,
        IFormFile file, CancellationToken ct)
    {
        var tenantId = await service.OnboardingTenantAsync(registrationId, ct);
        return await service.UploadAsync(tenantId, version, documentType, file.FileName, file.ContentType,
            await LegalFiles.ReadAsync(file, ct), ct);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public async Task<AssociationLegalView> Delete(Guid registrationId, Guid documentId, [FromBody] AssociationVerificationVersion input,
        CancellationToken ct) =>
        await service.DeleteDocumentAsync(await service.OnboardingTenantAsync(registrationId, ct), documentId, input.Version, ct);

    [HttpPost("submit")]
    public async Task<AssociationLegalView> Submit(Guid registrationId, AssociationVerificationVersion input, CancellationToken ct) =>
        await service.SubmitAsync(await service.OnboardingTenantAsync(registrationId, ct), input.Version, ct);

    [HttpGet("documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid registrationId, Guid documentId, CancellationToken ct) =>
        LegalFiles.Preview(this, await service.ReadDocumentAsync(await service.OnboardingTenantAsync(registrationId, ct), documentId, ct));
}

/// <summary>Legal dossier of an operating (or suspended) association: reverification, and the documents it has sent.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/legal-verification")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantLegalVerificationController(AssociationVerificationService service) : ControllerBase
{
    [HttpGet]
    public Task<AssociationLegalView> Get(Guid tenantId, CancellationToken ct)
    {
        service.Association(tenantId, write: false);
        return service.GetAsync(tenantId, ct);
    }

    [HttpPost("documents"), RequestSizeLimit(5_400_000)]
    public async Task<AssociationLegalView> Upload(Guid tenantId, [FromForm] long? version, [FromForm] string documentType,
        IFormFile file, CancellationToken ct)
    {
        service.Association(tenantId, write: true);
        return await service.UploadAsync(tenantId, version, documentType, file.FileName, file.ContentType,
            await LegalFiles.ReadAsync(file, ct), ct);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public Task<AssociationLegalView> Delete(Guid tenantId, Guid documentId, [FromBody] AssociationVerificationVersion input, CancellationToken ct)
    {
        service.Association(tenantId, write: true);
        return service.DeleteDocumentAsync(tenantId, documentId, input.Version, ct);
    }

    [HttpPost("submit")]
    public Task<AssociationLegalView> Submit(Guid tenantId, AssociationVerificationVersion input, CancellationToken ct)
    {
        service.Association(tenantId, write: true);
        return service.SubmitAsync(tenantId, input.Version, ct);
    }

    [HttpGet("documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid documentId, CancellationToken ct)
    {
        service.Association(tenantId, write: false);
        return LegalFiles.Preview(this, await service.ReadDocumentAsync(tenantId, documentId, ct));
    }
}

/// <summary>The platform's review of association legal dossiers (Super Admin).</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAssociationVerificationsController(AssociationVerificationService service) : ControllerBase
{
    [HttpGet("api/admin/association-verifications")]
    public Task<IReadOnlyList<AssociationVerificationQueueItem>> Queue([FromQuery] string? status, CancellationToken ct) =>
        service.QueueAsync(status, ct);

    [HttpGet("api/admin/tenants/{tenantId:guid}/legal-verification")]
    public Task<AssociationLegalView> Get(Guid tenantId, CancellationToken ct) => service.AdminGetAsync(tenantId, ct);

    [HttpGet("api/admin/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid documentId, CancellationToken ct) =>
        LegalFiles.Preview(this, await service.AdminReadDocumentAsync(tenantId, documentId, ct));

    [HttpPost("api/admin/tenants/{tenantId:guid}/legal-verification/reverification")]
    public Task<AssociationLegalView> Reverify(Guid tenantId, AssociationReverificationRequest input, CancellationToken ct) =>
        service.OpenReverificationAsync(tenantId, input, ct);

    [HttpPost("api/admin/association-verifications/{verificationId:guid}/approve")]
    public Task<AssociationLegalView> Approve(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        service.ApproveAsync(verificationId, input, ct);

    [HttpPost("api/admin/association-verifications/{verificationId:guid}/reject")]
    public Task<AssociationLegalView> Reject(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        service.RejectAsync(verificationId, input, ct);

    [HttpPost("api/admin/association-verifications/{verificationId:guid}/request-more-info")]
    public Task<AssociationLegalView> MoreInfo(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        service.RequestMoreInfoAsync(verificationId, input, ct);

    [HttpPost("api/admin/association-verifications/{verificationId:guid}/cancel")]
    public Task<AssociationLegalView> Cancel(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        service.CancelAsync(verificationId, input, ct);

    [HttpPost("api/admin/association-verifications/{verificationId:guid}/suspend")]
    public Task<AssociationLegalView> Suspend(Guid verificationId, AssociationVerificationVersion input, CancellationToken ct) =>
        service.SuspendOverdueAsync(verificationId, input, ct);
}

/// <summary>Anonymous badge on an association's public pages: verified or not, and since when (no documents or reasons).</summary>
[ApiController]
[Route("api/public/associations/{tenantId:guid}/legal-badge")]
[AllowAnonymous]
[ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
public sealed class PublicAssociationLegalBadgeController(AssociationVerificationService service) : ControllerBase
{
    [HttpGet]
    public Task<AssociationLegalBadge> Get(Guid tenantId, CancellationToken ct) => service.BadgeAsync(tenantId, ct);
}

internal static class LegalFiles
{
    public static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is < 1 or > AssociationVerificationService.MaximumFileBytes)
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
