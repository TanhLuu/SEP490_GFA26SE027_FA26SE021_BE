using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiStatistics;
public sealed record GetAiStatisticsQuery(string Correlation) : IQuery<object>;
