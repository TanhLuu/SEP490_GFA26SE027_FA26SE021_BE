using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/admin/email-templates"), Authorize(Policy = NotificationAuthentication.AdminPolicy)]
public sealed class EmailTemplatesController(INotificationAdministration administration) : ControllerBase
{
    [HttpGet]
    public Task<TemplateView[]> List(CancellationToken ct) => administration.GetTemplates(ct);
    [HttpGet("{templateId:guid}")]
    public Task<TemplateView> Detail(Guid templateId, CancellationToken ct) => administration.GetTemplate(templateId, ct);
    [HttpGet("{templateId:guid}/versions")]
    public async Task<TemplateVersionView[]> Versions(Guid templateId, CancellationToken ct) => (await administration.GetTemplate(templateId, ct)).Versions;
    [HttpPost("{templateId:guid}/versions")]
    public async Task<ActionResult<TemplateVersionView>> Create(Guid templateId, NewTemplateVersion request, CancellationToken ct)
    {
        var version = await administration.CreateTemplateVersion(templateId, request, ct);
        return StatusCode(StatusCodes.Status201Created, version);
    }
    [HttpPost("{templateId:guid}/versions/{versionId:guid}/activate")]
    public Task<TemplateVersionView> Activate(Guid templateId, Guid versionId, ActivateTemplateVersion request, CancellationToken ct) =>
        administration.SetTemplateVersionActive(templateId, versionId, request, ct);
}
