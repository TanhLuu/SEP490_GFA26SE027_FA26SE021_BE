namespace BizConnect.PlatformTenant.Application.Features.Community.Queries;
public sealed record VotingCapability(Guid TenantId, string CapabilityCode, bool IsEnabled, DateTimeOffset EvaluatedAt);
