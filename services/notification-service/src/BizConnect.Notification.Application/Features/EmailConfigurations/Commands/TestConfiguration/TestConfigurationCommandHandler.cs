using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;

public sealed class TestConfigurationCommandHandler(IEmailConfigurationStore store, IEmailTransport transport)
    : IRequestHandler<TestConfigurationCommand, ValidationView>
{
    public async Task<ValidationView> Handle(TestConfigurationCommand command, CancellationToken ct)
    {
        var entity = await store.CurrentAsync(ct);
        var errors = new List<string>();
        if (entity is null) errors.Add("EMAIL_CONFIGURATION_NOT_FOUND");
        else
        {
            try { EmailConfigurationRules.Configuration(entity); }
            catch (AdminFault error) { errors.Add(error.Code); }
        }
        if (errors.Count != 0) return new(false, false, "CONFIGURATION_INVALID", errors.ToArray());
        EmailTransportResult result;
        try { result = await transport.VerifyAsync(EmailConnection.From(entity!), ct); }
        catch (OperationCanceledException) { result = new(TransportCategory.Cancelled); }
        catch { result = new(TransportCategory.ProviderError); }
        return new(true, result.Success, result.Success ? "SMTP_VERIFIED" : result.Code, result.Success ? [] : [result.Code]);
    }
}
