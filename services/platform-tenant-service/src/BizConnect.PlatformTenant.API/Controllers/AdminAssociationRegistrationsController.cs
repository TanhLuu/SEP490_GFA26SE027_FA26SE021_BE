using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/association-registrations")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminAssociationRegistrationsController(
    IAssociationRegistrationService registrationService,
    ITenantOnboardingService tenantOnboardingService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<AssociationRegistrationListItemResponse>>(
        StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<AssociationRegistrationListItemResponse>>> GetPage(
        [FromQuery] AssociationRegistrationStatus? status,
        [FromQuery] DateTimeOffset? submittedFrom,
        [FromQuery] DateTimeOffset? submittedTo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await registrationService.GetAdminPageAsync(
            status,
            submittedFrom,
            submittedTo,
            page,
            pageSize,
            cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssociationRegistrationResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await registrationService.GetAdminByIdAsync(id, cancellationToken));

    [HttpPost("{id:guid}/start-review")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> StartReview(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await registrationService.StartReviewAsync(id, cancellationToken));

    [HttpPost("{id:guid}/request-information")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> RequestInformation(
        Guid id,
        RequestRegistrationInformationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await registrationService.RequestInformationAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> Reject(
        Guid id,
        RejectAssociationRegistrationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await registrationService.RejectAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<AssociationRegistrationApprovalResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationApprovalResponse>> Approve(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await tenantOnboardingService.ApproveRegistrationAsync(id, cancellationToken));
}
