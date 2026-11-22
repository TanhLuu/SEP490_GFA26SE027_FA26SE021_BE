using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiProviders;
public sealed class GetAiProvidersQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetAiProvidersQuery, object>
{
    public Task<object> Handle(GetAiProvidersQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.Providers, null, null, null, request.Correlation, ct);
}
