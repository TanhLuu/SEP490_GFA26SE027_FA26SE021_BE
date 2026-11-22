using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiProviderConnection;
public sealed class TestAiProviderConnectionCommandHandler(AiAdministrationActions actions) : IRequestHandler<TestAiProviderConnectionCommand, object>
{
    public Task<object> Handle(TestAiProviderConnectionCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.TestProvider, request.ProviderCode, null, new { }, request.Correlation, ct);
}
