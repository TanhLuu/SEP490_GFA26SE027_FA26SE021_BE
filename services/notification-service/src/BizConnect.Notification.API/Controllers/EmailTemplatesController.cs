using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;
using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;
using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/admin/email-templates"), Authorize(Policy = NotificationAuthentication.AdminPolicy)]
public sealed class EmailTemplatesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<TemplateView[]> List(CancellationToken ct) => mediator.Send(new GetTemplatesQuery(), ct);
    [HttpGet("{templateId:guid}")]
    public Task<TemplateView> Detail(Guid templateId, CancellationToken ct) => mediator.Send(new GetTemplateQuery(templateId), ct);
    [HttpGet("{templateId:guid}/versions")]
    public async Task<TemplateVersionView[]> Versions(Guid templateId, CancellationToken ct) => (await mediator.Send(new GetTemplateQuery(templateId), ct)).Versions;
    [HttpPost("{templateId:guid}/versions")]
    public async Task<ActionResult<TemplateVersionView>> Create(Guid templateId, NewTemplateVersion request, CancellationToken ct)
    {
        var version = await mediator.Send(new CreateTemplateVersionCommand(templateId, request), ct);
        return StatusCode(StatusCodes.Status201Created, version);
    }
    [HttpPost("{templateId:guid}/versions/{versionId:guid}/activate")]
    public Task<TemplateVersionView> Activate(Guid templateId, Guid versionId, ActivateTemplateVersion request, CancellationToken ct) =>
        mediator.Send(new SetTemplateVersionActiveCommand(templateId, versionId, request), ct);
}
