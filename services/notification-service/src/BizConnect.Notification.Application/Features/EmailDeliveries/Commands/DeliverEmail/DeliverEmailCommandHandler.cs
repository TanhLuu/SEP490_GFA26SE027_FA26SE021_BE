using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Domain.Enums;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;

/// <summary>Sends one platform e-mail at most once per request id. Failures come back as a result code, never as an exception.</summary>
public sealed class DeliverEmailCommandHandler(IEmailDeliveryStore store, SafeTemplateRenderer renderer, IEmailTransport transport)
    : IRequestHandler<DeliverEmailCommand, EmailDeliveryResult>
{
    public async Task<EmailDeliveryResult> Handle(DeliverEmailCommand command, CancellationToken ct)
    {
        var request = command.Request;
        try
        {
            renderer.ValidateRequest(request);
            var identity = new DeliveryIdentity(request.RequestId, request.RecipientAccountId, request.TemplateCode);
            var existing = await store.FindAsync(identity, ct);
            if (existing is not null) return existing;
            var active = await store.GetActiveConfigurationAsync(ct) ?? throw new AdminFault(409, "EMAIL_CONFIGURATION_NOT_ACTIVE");
            EmailConfigurationRules.Configuration(active);
            // The platform SMTP sender is the only provider; an ACTIVE configuration is what enables it.
            var configuration = EmailConnection.From(active);
            var template = await store.GetActiveTemplateAsync(request.TemplateCode, ct);
            var message = renderer.Render(template, request);
            var claim = await store.ClaimAsync(new(request.RequestId, request.RecipientAccountId, request.TemplateCode,
                template.TopicCode, template.VersionId), ct);
            if (claim.Existing is not null) return claim.Existing;
            var attemptId = claim.ClaimedAttemptId!.Value;
            EmailTransportResult result;
            try { result = await transport.SendAsync(configuration, message, ct); }
            catch (OperationCanceledException) { result = new(TransportCategory.Cancelled); }
            catch { result = new(TransportCategory.ProviderError); } // Never propagate a provider message containing transient content.
            // Persist safe completion even if the caller cancelled after the durable claim. No raw-token retry is queued:
            // the source must issue a new action/request; an SMTP acceptance lost to a crash is deliberately not resent.
            using var completion = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await store.CompleteAsync(attemptId, result, completion.Token);
            return new(request.RequestId, attemptId, result.Success ? DeliveryStatus.SENT : DeliveryStatus.FAILED,
                result.Success ? "SMTP_ACCEPTED" : result.Code);
        }
        catch (AdminFault error) { return new(request.RequestId, null, null, error.Code); }
        catch (OperationCanceledException) { return new(request.RequestId, null, null, "SMTP_CANCELLED"); }
        catch { return new(request.RequestId, null, null, "EMAIL_DELIVERY_STORAGE_UNAVAILABLE"); }
    }
}
