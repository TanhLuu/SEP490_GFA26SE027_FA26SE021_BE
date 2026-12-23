using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/internal/company/membership-invitation-email"), ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = CompanyDeliveryAuthentication.Policy), RequestSizeLimit(32768)]
public sealed class CompanyEmailDeliveriesController(IMediator mediator, ILogger<CompanyEmailDeliveriesController> logger)
    : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Deliver(InternalEmailDelivery request, CancellationToken ct)
    {
        // Company-owned templates only: package renewal reminders and registration results.
        if (request.TemplateCode is not ("MEMBERSHIP_RENEWAL_REMINDER"
            or "BUSINESS_REGISTRATION_APPROVED" or "BUSINESS_REGISTRATION_MORE_INFO" or "BUSINESS_REGISTRATION_CANCELLED"))
            throw new AdminFault(400, "EMAIL_TEMPLATE_NOT_SUPPORTED");
        if (request.CorrelationId is not { Length: > 0 and <= 64 } ||
            !request.CorrelationId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ||
            Request.Headers.TryGetValue("X-Correlation-ID", out var header) && (header.Count != 1 || header[0] != request.CorrelationId))
            throw new AdminFault(400, "EMAIL_DELIVERY_INVALID");
        Response.Headers["X-Correlation-ID"] = request.CorrelationId;
        var result = await mediator.Send(new DeliverEmailCommand(new(request.RequestId, request.TemplateCode, request.RecipientAccountId,
            request.RecipientEmail, request.RecipientDisplayName, request.TemplateVariables,
            Guid.TryParse(request.CorrelationId, out var correlation) ? correlation : null)), ct);
        logger.LogInformation("Company email result. RequestId={RequestId}, AttemptId={AttemptId}, Code={Code}, CorrelationId={CorrelationId}",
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
