using BizConnect.Contracts.Notification.V1;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.Notification.API.GrpcServices;

public sealed class GrpcNotificationEmailService(IMediator mediator, ILogger<GrpcNotificationEmailService> logger)
    : NotificationEmailService.NotificationEmailServiceBase
{
    [Authorize(Policy = InternalDeliveryAuthentication.Policy)]
    public override Task<DeliverEmailResponse> DeliverEmail(DeliverEmailRequest request, ServerCallContext context)
    {
        if (request.TemplateCode is not ("EMAIL_VERIFICATION" or "PASSWORD_RESET" or "ASSOCIATION_STAFF_INVITATION" or "ASSOCIATION_ADMIN_WELCOME"))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "EMAIL_TEMPLATE_NOT_SUPPORTED"));
        return ExecuteAsync(request, context);
    }

    [Authorize(Policy = CompanyDeliveryAuthentication.Policy)]
    public override Task<DeliverEmailResponse> DeliverMembershipInvitationEmail(DeliverEmailRequest request, ServerCallContext context)
    {
        if (request.TemplateCode != "MEMBERSHIP_INVITATION")
            throw new RpcException(new Status(StatusCode.InvalidArgument, "EMAIL_TEMPLATE_NOT_SUPPORTED"));
        return ExecuteAsync(request, context);
    }

    private async Task<DeliverEmailResponse> ExecuteAsync(DeliverEmailRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.RequestId, out var requestId) || requestId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.TemplateCode) ||
            string.IsNullOrWhiteSpace(request.RecipientEmail))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "EMAIL_DELIVERY_INVALID"));
        }

        if (request.CorrelationId is not { Length: > 0 and <= 64 } ||
            !request.CorrelationId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "EMAIL_DELIVERY_INVALID"));
        }

        var metadataCorrelation = context.RequestHeaders.GetValue("x-correlation-id");
        if (metadataCorrelation != request.CorrelationId)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "EMAIL_DELIVERY_INVALID"));

        Guid? recipientAccountId = string.IsNullOrWhiteSpace(request.RecipientAccountId)
            ? null
            : Guid.TryParse(request.RecipientAccountId, out var recipient) && recipient != Guid.Empty ? recipient
                : throw new RpcException(new Status(StatusCode.InvalidArgument, "EMAIL_DELIVERY_INVALID"));

        var templateVars = request.TemplateVariables.Select(x => new EmailVariable(x.Name, x.Value)).ToArray();
        Guid? correlation = Guid.TryParse(request.CorrelationId, out var corr) ? corr : null;

        var command = new DeliverEmailCommand(new(
            requestId,
            request.TemplateCode,
            recipientAccountId,
            request.RecipientEmail,
            string.IsNullOrWhiteSpace(request.RecipientDisplayName) ? null : request.RecipientDisplayName,
            templateVars,
            correlation));

        var result = await mediator.Send(command, context.CancellationToken);
        logger.LogInformation("IAM email result via gRPC. RequestId={RequestId}, AttemptId={AttemptId}, Code={Code}, CorrelationId={CorrelationId}",
            result.RequestId, result.DeliveryAttemptId, result.Code, request.CorrelationId);

        if (result.DeliveryAttemptId is not null)
        {
            return new DeliverEmailResponse
            {
                RequestId = result.RequestId.ToString("D"),
                Accepted = result.Status == BizConnect.Notification.Domain.Enums.DeliveryStatus.SENT,
                DeliveryAttemptId = result.DeliveryAttemptId?.ToString("D") ?? string.Empty,
                Status = result.Status?.ToString() ?? string.Empty,
                Code = result.Code
            };
        }

        var rpcCode = result.Code switch
        {
            "EMAIL_TEMPLATE_NOT_SUPPORTED" or "EMAIL_DELIVERY_INVALID" or "EMAIL_TEMPLATE_VARIABLE_INVALID" or "EMAIL_TEMPLATE_INVALID" or "TEMPLATE_PLACEHOLDER_INVALID" => StatusCode.InvalidArgument,
            "EMAIL_TEMPLATE_NOT_FOUND" => StatusCode.NotFound,
            "EMAIL_DELIVERY_STORAGE_UNAVAILABLE" => StatusCode.Unavailable,
            _ => StatusCode.FailedPrecondition
        };

        throw new RpcException(new Status(rpcCode, result.Code));
    }
}
