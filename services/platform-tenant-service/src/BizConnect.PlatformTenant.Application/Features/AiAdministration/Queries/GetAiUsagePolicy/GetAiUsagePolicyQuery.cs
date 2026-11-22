using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiUsagePolicy;
public sealed record GetAiUsagePolicyQuery(string Correlation) : IQuery<object>;
