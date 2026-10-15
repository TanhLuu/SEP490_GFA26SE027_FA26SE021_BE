using BizConnect.CompanyMembership.Application.Business;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AiAssistantController(IMediator mediator) : ControllerBase
{
    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations")]
    public async Task<ActionResult<AiConversationView>> Create([FromRoute] Guid tenantId, [FromRoute] Guid companyId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Create, tenantId, companyId, null, null), ct));

    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<AiAnswerView>> Answer([FromRoute] Guid tenantId, [FromRoute] Guid companyId, [FromRoute] Guid conversationId,
        AiAssistantInput input, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Answer, tenantId, companyId, conversationId, input), ct));

    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/deactivate")]
    public async Task<ActionResult<AiConversationView>> Deactivate([FromRoute] Guid tenantId, [FromRoute] Guid companyId, [FromRoute] Guid conversationId, CancellationToken ct) =>
        Ok(await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Deactivate, tenantId, companyId, conversationId, null), ct));
}
