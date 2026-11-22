using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiModels;
public sealed record GetAiModelsQuery(string Correlation) : IQuery<object>;
