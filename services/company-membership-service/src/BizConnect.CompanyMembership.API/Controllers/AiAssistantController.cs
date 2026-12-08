using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AiAssistantController(IMediator mediator, IOptions<JsonOptions> json) : ControllerBase
{
    [HttpGet("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/documents/{documentId:guid}/content")]
    public async Task<ActionResult<BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries.AssistantDocumentContent>> DocumentContent(
        Guid companyId, Guid tenantId, Guid documentId, CancellationToken ct) =>
        Ok(await mediator.Send(new BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries.AssistantDocumentContentQuery(companyId, tenantId, documentId), ct));
    [HttpGet("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/documents")]
    public async Task<ActionResult<IReadOnlyList<AssistantDocumentView>>> Documents(Guid companyId, Guid tenantId, CancellationToken ct)
        => Ok(await mediator.Send(new BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries.AssistantDocumentsQuery(companyId, tenantId), ct));
    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations")]
    public async Task<ActionResult<AiConversationView>> Create([FromRoute] Guid tenantId, [FromRoute] Guid companyId, CancellationToken ct) => Ok(await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Create, tenantId, companyId, null, null), ct));
    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<AiAnswerView>> Answer([FromRoute] Guid tenantId, [FromRoute] Guid companyId, [FromRoute] Guid conversationId, AiAssistantInput input, CancellationToken ct) => Ok(await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Answer, tenantId, companyId, conversationId, input), ct));
    /// <summary>Same answer as <see cref = "Answer"/>, sent as server-sent events: <c>delta</c> pieces while the model
    /// writes, then <c>done</c> with the validated answer (which replaces the pieces) or <c>error</c>.
    /// Failures before the first event are ordinary problem responses.</summary>
    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages/stream")]
    [Produces("text/event-stream")]
    public async Task Stream([FromRoute] Guid tenantId, [FromRoute] Guid companyId, [FromRoute] Guid conversationId, AiAssistantInput input, CancellationToken ct)
    {
        var started = false;
        async Task Send(string name, object data, CancellationToken token)
        {
            if (!started)
            {
                started = true;
                Response.StatusCode = StatusCodes.Status200OK;
                Response.ContentType = "text/event-stream";
                Response.Headers.CacheControl = "no-store";
                Response.Headers["X-Accel-Buffering"] = "no";
                HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            }

            await Response.WriteAsync($"event: {name}\ndata: {JsonSerializer.Serialize(data, json.Value.JsonSerializerOptions)}\n\n", token);
            await Response.Body.FlushAsync(token);
        }

        try
        {
            var answer = await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Answer, tenantId, companyId, conversationId, input, (text, token) => Send("delta", new { text }, token), (progress, token) => Send("progress", progress, token)), ct);
            await Send("done", answer, ct);
        }
        catch (BusinessException error)when (started)
        {
            await Send("error", new { code = error.Code, maxQuestionChars = error.MaxQuestionChars }, ct);
        }
    }

    [HttpPost("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/deactivate")]
    public async Task<ActionResult<AiConversationView>> Deactivate([FromRoute] Guid tenantId, [FromRoute] Guid companyId, [FromRoute] Guid conversationId, CancellationToken ct) => Ok(await mediator.Send(new AiAssistantCommand(AiAssistantOperation.Deactivate, tenantId, companyId, conversationId, null), ct));
}
