using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiModelConnection;
public sealed class TestAiModelConnectionCommandHandler(AiAdministrationActions actions) : IRequestHandler<TestAiModelConnectionCommand, object>
{
    public Task<object> Handle(TestAiModelConnectionCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.TestModel, request.ModelCode, null, request.Request, request.Correlation, ct);
}
