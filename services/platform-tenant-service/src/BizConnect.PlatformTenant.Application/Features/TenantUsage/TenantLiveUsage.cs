namespace BizConnect.PlatformTenant.Application.Features.TenantUsage;
public sealed record TenantLiveUsage(Guid TenantId, long ActiveMembers, long ReservedMembers, long ChatQuestionsUsed, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset ObservedAt);
