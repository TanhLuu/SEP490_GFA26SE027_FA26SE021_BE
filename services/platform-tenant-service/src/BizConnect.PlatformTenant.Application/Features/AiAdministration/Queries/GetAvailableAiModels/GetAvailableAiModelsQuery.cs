using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAvailableAiModels;
public sealed record GetAvailableAiModelsQuery(string ProviderCode, string Correlation) : IQuery<object>;
