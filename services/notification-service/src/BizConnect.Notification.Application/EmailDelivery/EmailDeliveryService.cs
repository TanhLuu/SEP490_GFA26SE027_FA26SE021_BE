using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Application.EmailDelivery;

public sealed class EmailDeliveryService(IEmailDeliveryStore store, SafeTemplateRenderer renderer, IEmailTransport transport) : IEmailDeliveryService
{
    public async Task<EmailDeliveryResult> DeliverEmailAsync(EmailDeliveryRequest request, CancellationToken ct = default)
    {
        try
        {
            DeliveryPolicy.ValidateRequest(request);
            var identity = new DeliveryIdentity(request.RequestId, request.RecipientAccountId, request.TemplateCode, request.Locale);
            var existing = await store.FindAsync(identity, ct);
            if (existing is not null) return existing;
            var configuration = await store.GetActiveConfigurationAsync(ct);
            var template = await store.GetActiveTemplateAsync(request.TemplateCode, request.Locale, ct);
            var message = renderer.Render(template, request);
            var claim = await store.ClaimAsync(new(request.RequestId, request.RecipientAccountId, request.TemplateCode, request.Locale,
                template.TopicId, template.VersionId, configuration.ProviderId), ct);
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
