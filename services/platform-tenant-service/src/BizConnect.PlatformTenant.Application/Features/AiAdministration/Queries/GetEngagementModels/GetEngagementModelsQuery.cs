using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModels;
public sealed record GetEngagementModelsQuery(string Correlation) : IQuery<object>;
