using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiProviders;
public sealed record GetAiProvidersQuery(string Correlation) : IQuery<object>;
