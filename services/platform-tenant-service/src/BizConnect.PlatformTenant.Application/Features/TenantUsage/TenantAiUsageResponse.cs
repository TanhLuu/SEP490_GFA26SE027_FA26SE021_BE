namespace BizConnect.PlatformTenant.Application.Features.TenantUsage;
/// <summary>AI use of one association in the current Vietnam month. A figure is null when the service that counts it could
/// not be read. <c>QuestionsUsed</c> adds up every member; the package limits questions per member.</summary>
public sealed record TenantAiUsageResponse(Guid TenantId, long? QuestionsUsed, long? AnalysesUsed, long? AnalysesLimit,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd);
