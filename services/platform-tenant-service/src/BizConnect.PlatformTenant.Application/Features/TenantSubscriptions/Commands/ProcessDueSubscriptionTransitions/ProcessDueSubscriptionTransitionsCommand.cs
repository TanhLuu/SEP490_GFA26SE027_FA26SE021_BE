using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ProcessDueSubscriptionTransitions;
public sealed record ProcessDueSubscriptionTransitionsCommand(int batchSize) : IRequest<int>;
