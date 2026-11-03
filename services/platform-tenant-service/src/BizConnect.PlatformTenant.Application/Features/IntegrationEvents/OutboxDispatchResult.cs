namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public sealed record OutboxDispatchResult(int Attempted, int Published, int Failed);
