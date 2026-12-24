using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModel;
public sealed record GetEngagementModelQuery(string Correlation) : IQuery<object>;
