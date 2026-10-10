using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/association-registrations")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
public sealed class AssociationRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id:guid}/select-plan")]
    public async Task<ActionResult<object>> SelectInitialPlan(Guid id, BizConnect.PlatformTenant.Application.Tenants.SelectInitialPlanRequest request, CancellationToken ct)
        => Ok(new { subscriptionId = await mediator.Send(new BizConnect.PlatformTenant.Application.Tenants.SelectInitialPlanCommand(id, request.PlanVersionId), ct) });

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AssociationRegistrationResponse>> CreateDraft(
        CreateAssociationRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.AssociationRegistrations.Commands.CreateDraft.CreateDraftCommand(request), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = response.AssociationRegistrationId }, response);
    }

    [HttpGet("mine")]
    [ProducesResponseType<IReadOnlyList<AssociationRegistrationListItemResponse>>(
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<AssociationRegistrationListItemResponse>>> GetMine(
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AssociationRegistrations.Queries.GetMine.GetMineQuery(), cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssociationRegistrationResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AssociationRegistrations.Queries.GetById.GetByIdQuery(id), cancellationToken));

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> Update(
        Guid id,
        UpdateAssociationRegistrationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AssociationRegistrations.Commands.Update.UpdateCommand(id, request), cancellationToken));

    [HttpPost("{id:guid}/submit")]
    [Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AssociationRegistrationResponse>> Submit(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AssociationRegistrations.Commands.Submit.SubmitCommand(id), cancellationToken));

    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> Withdraw(
        Guid id,
        WithdrawAssociationRegistrationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AssociationRegistrations.Commands.Withdraw.WithdrawCommand(id, request), cancellationToken));

    [HttpPost("{id:guid}/documents")]
    [ProducesResponseType<AssociationRegistrationDocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationDocumentResponse>> AddDocument(
        Guid id,
        AddAssociationRegistrationDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.AssociationRegistrations.Commands.AddDocument.AddDocumentCommand(id, request), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpDelete("{id:guid}/documents/{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteDocument(
        Guid id,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        await mediator.Send(new CQRS.AssociationRegistrations.Commands.DeleteDocument.DeleteDocumentCommand(id, documentId), cancellationToken);
        return NoContent();
    }

    [HttpPost("{registrationId:guid}/information-requests/{requestId:guid}/respond")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> Respond(
        Guid registrationId,
        Guid requestId,
        RespondRegistrationInformationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AssociationRegistrations.Commands.Respond.RespondCommand(registrationId, requestId, request), cancellationToken));
}
