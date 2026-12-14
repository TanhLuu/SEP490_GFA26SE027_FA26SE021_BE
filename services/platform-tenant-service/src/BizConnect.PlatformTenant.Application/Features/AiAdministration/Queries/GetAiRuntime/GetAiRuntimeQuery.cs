using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiRuntime;
public sealed record GetAiRuntimeQuery(string Correlation) : IQuery<object>;
