using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiUsagePolicy;
public sealed record UpdateAiUsagePolicyCommand(AiUsagePolicyRequest Request, string Correlation) : ICommand<object>;
