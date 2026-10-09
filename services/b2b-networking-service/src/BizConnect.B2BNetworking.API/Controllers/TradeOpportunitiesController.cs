using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record RequirementInput([Required] string RequirementType, [Required] string RequirementText, bool IsMandatory = false);
public sealed record TradeOpportunityInput([Required] string Title, [Required] string Description,
    [Required] string SourceType, [Required] string Visibility, string? ExternalPartyName = null,
    DateTimeOffset? ValidUntil = null, IReadOnlyCollection<RequirementInput>? Requirements = null)
{
    public TradeOpportunityDetails ToDetails() => new(Title, Description, SourceType, ExternalPartyName, Visibility, ValidUntil);
    public IReadOnlyCollection<RequirementDetails> ToRequirements() => Requirements?.Select(x =>
        new RequirementDetails(x.RequirementType, x.RequirementText, x.IsMandatory)).ToArray() ?? [];
}
public sealed record InviteCompanyInput(Guid CompanyId);
public sealed record SavedOpportunityInput([Required] string ObjectType, Guid ObjectId);

[ApiController]
[Authorize]
[Route("api/tenants/{tenantId:guid}/b2b/opportunities")]
[ProducesResponseType(typeof(ProblemDetails), 400)]
[ProducesResponseType(typeof(ProblemDetails), 401)]
[ProducesResponseType(typeof(ProblemDetails), 403)]
[ProducesResponseType(typeof(ProblemDetails), 404)]
[ProducesResponseType(typeof(ProblemDetails), 409)]
[ProducesResponseType(typeof(ProblemDetails), 503)]
public sealed class TradeOpportunitiesController(ISender sender) : ControllerBase
{
    [HttpGet("invitations")]
    public Task<PagedResult<InvitationView>> SentInvitations(Guid tenantId, Guid? opportunityId, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetSentOpportunityInvitationsQuery(tenantId, opportunityId, status, page, pageSize), ct);

    [HttpPost]
    public async Task<ActionResult<TradeOpportunityView>> Create(Guid tenantId, TradeOpportunityInput input, CancellationToken ct)
    {
        var opportunity = await sender.Send(new CreateTradeOpportunityCommand(tenantId, input.ToDetails(), input.ToRequirements()), ct);
        return CreatedAtAction(nameof(GetManaged), new { tenantId, id = opportunity.TradeOpportunityId }, opportunity);
    }
    [HttpPut("{id:guid}")]
    public Task<TradeOpportunityView> Update(Guid tenantId, Guid id, TradeOpportunityInput input, CancellationToken ct) =>
        sender.Send(new UpdateTradeOpportunityCommand(tenantId, id, input.ToDetails(), input.ToRequirements()), ct);
    [HttpPost("{id:guid}/open")]
    public Task<TradeOpportunityView> Open(Guid tenantId, Guid id, CancellationToken ct) =>
        sender.Send(new OpenTradeOpportunityCommand(tenantId, id), ct);
    [HttpPost("{id:guid}/close")]
    public Task<TradeOpportunityView> Close(Guid tenantId, Guid id, CancellationToken ct) =>
        sender.Send(new CloseTradeOpportunityCommand(tenantId, id), ct);
    [HttpPost("{id:guid}/cancel")]
    public Task<TradeOpportunityView> Cancel(Guid tenantId, Guid id, CancellationToken ct) =>
        sender.Send(new CancelTradeOpportunityCommand(tenantId, id), ct);
    [HttpPost("{id:guid}/invitations")]
    public Task<InvitationView> Invite(Guid tenantId, Guid id, InviteCompanyInput input, CancellationToken ct) =>
        sender.Send(new InviteCompanyToOpportunityCommand(tenantId, id, input.CompanyId), ct);
    [HttpPost("{id:guid}/invitations/{invitationId:guid}/cancel")]
    public Task<InvitationView> CancelInvitation(Guid tenantId, Guid id, Guid invitationId, CancellationToken ct) =>
        sender.Send(new CancelOpportunityInvitationCommand(tenantId, id, invitationId), ct);
    [HttpGet("management")]
    public Task<PagedResult<TradeOpportunityView>> GetManagedList(Guid tenantId, [FromQuery] string? status,
        [FromQuery] string? sourceType, [FromQuery] string? visibility, [FromQuery] string? keyword,
        CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetTradeOpportunitiesQuery(tenantId, status, sourceType, visibility, keyword, page, pageSize), ct);
    [HttpGet("management/{id:guid}")]
    public Task<TradeOpportunityView> GetManaged(Guid tenantId, Guid id, CancellationToken ct) =>
        sender.Send(new GetTradeOpportunityQuery(tenantId, id, Management: true), ct);
    [HttpGet]
    public Task<PagedResult<TradeOpportunityView>> Search(Guid tenantId, [FromQuery] string? keyword,
        [FromQuery] string? sourceType, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new SearchAvailableTradeOpportunitiesQuery(tenantId, keyword, sourceType, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<TradeOpportunityView> Get(Guid tenantId, Guid id, CancellationToken ct) =>
        sender.Send(new GetTradeOpportunityQuery(tenantId, id), ct);
}

[ApiController]
[Authorize]
[Route("api/companies/{companyId:guid}/b2b/opportunity-invitations")]
public sealed class OpportunityInvitationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<InvitationView>> Get(Guid companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetMyOpportunityInvitationsQuery(companyId, page, pageSize), ct);
    [HttpPost("{invitationId:guid}/accept")]
    public Task<InvitationView> Accept(Guid companyId, Guid invitationId, CancellationToken ct) =>
        sender.Send(new AcceptOpportunityInvitationCommand(companyId, invitationId), ct);
    [HttpPost("{invitationId:guid}/decline")]
    public Task<InvitationView> Decline(Guid companyId, Guid invitationId, CancellationToken ct) =>
        sender.Send(new DeclineOpportunityInvitationCommand(companyId, invitationId), ct);
}

[ApiController]
[Authorize]
[Route("api/companies/{companyId:guid}/b2b/saved-opportunities")]
public sealed class SavedOpportunitiesController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<SavedOpportunityView>> Save(Guid companyId, SavedOpportunityInput input, CancellationToken ct)
    {
        var bookmark = await sender.Send(new SaveOpportunityCommand(companyId, input.ObjectType, input.ObjectId), ct);
        return StatusCode(201, bookmark);
    }
    [HttpGet]
    public Task<PagedResult<SavedOpportunityView>> Get(Guid companyId, [FromQuery] string? objectType,
        CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetSavedOpportunitiesQuery(companyId, objectType, page, pageSize), ct);
    [HttpDelete("{savedOpportunityId:guid}")]
    public async Task<IActionResult> Remove(Guid companyId, Guid savedOpportunityId, CancellationToken ct)
    {
        await sender.Send(new RemoveSavedOpportunityCommand(companyId, savedOpportunityId), ct);
        return NoContent();
    }
}
