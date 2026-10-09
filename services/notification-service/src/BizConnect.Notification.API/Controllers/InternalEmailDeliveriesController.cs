using System.Text.Json.Serialization;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class InternalEmailDelivery
{
    public Guid RequestId { get; init; }
    public string TemplateCode { get; init; } = "";
    public string Locale { get; init; } = "";
    public Guid? RecipientAccountId { get; init; }
    public string RecipientEmail { get; init; } = "";
    public string? RecipientDisplayName { get; init; }
    public IReadOnlyList<EmailVariable> TemplateVariables { get; init; } = [];
    public string CorrelationId { get; init; } = "";
    public override string ToString() => "Transient internal email request (content omitted)";
}

[ApiController, Route("api/internal/email-deliveries"), ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = InternalDeliveryAuthentication.Policy), RequestSizeLimit(32768)]
public sealed class InternalEmailDeliveriesController(IMediator mediator, ILogger<InternalEmailDeliveriesController> logger)
    : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Deliver(InternalEmailDelivery request, CancellationToken ct)
    {
        if (request.TemplateCode is not ("EMAIL_VERIFICATION" or "PASSWORD_RESET" or "ASSOCIATION_STAFF_INVITATION"))
            throw new AdminFault(400, "EMAIL_TEMPLATE_NOT_SUPPORTED");
        if (request.CorrelationId is not { Length: > 0 and <= 64 } ||
            !request.CorrelationId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ||
            Request.Headers.TryGetValue("X-Correlation-ID", out var header) && (header.Count != 1 || header[0] != request.CorrelationId))
            throw new AdminFault(400, "EMAIL_DELIVERY_INVALID");
        Response.Headers["X-Correlation-ID"] = request.CorrelationId;
        var result = await mediator.Send(new DeliverEmailCommand(new(request.RequestId, request.TemplateCode, request.Locale, request.RecipientAccountId,
            request.RecipientEmail, request.RecipientDisplayName, request.TemplateVariables,
            Guid.TryParse(request.CorrelationId, out var correlation) ? correlation : null)), ct);
        logger.LogInformation("IAM email result. RequestId={RequestId}, AttemptId={AttemptId}, Code={Code}, CorrelationId={CorrelationId}",
            result.RequestId, result.DeliveryAttemptId, result.Code, request.CorrelationId);
        // Safe metadata only: never echo request, variables, recipient address, URL or provider body.
        if (result.DeliveryAttemptId is not null) return Ok(result);
        var status = result.Code switch
        {
            "EMAIL_TEMPLATE_NOT_SUPPORTED" or "EMAIL_DELIVERY_INVALID" or "EMAIL_TEMPLATE_VARIABLE_INVALID" or "EMAIL_TEMPLATE_INVALID" or "TEMPLATE_PLACEHOLDER_INVALID" => 400,
            "EMAIL_TEMPLATE_NOT_FOUND" => 404,
            "EMAIL_DELIVERY_STORAGE_UNAVAILABLE" => 503,
            _ => 409
        };
        throw new AdminFault(status, result.Code);
    }
}
