using System.ComponentModel.DataAnnotations;

namespace BizConnect.PlatformTenant.Application.AiAdministration;

// Providers are self-hosted model servers reached by base URL; AI validates the address.
public sealed record AiProviderRequest(
    [Required, StringLength(128)] string DisplayName,
    [Required, StringLength(512)] string BaseUrl,
    bool IsEnabled);
public sealed record AiEntitlementResyncResponse(int Sent, int Failed = 0);
public sealed record AiModelRequest(
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode,
    [Required, StringLength(128)] string DisplayName,
    [Required, StringLength(128)] string ProviderModelName,
    [Required, RegularExpression("CHAT|EMBEDDING")] string ModelKind,
    [Range(1, int.MaxValue)] int? ContextWindow,
    [Range(1, int.MaxValue)] int? MaxOutputTokens,
    bool IsEnabled);
public sealed record AiProviderResponse(Guid Id, string Code, string DisplayName,
    string BaseUrl, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelResponse(Guid Id, Guid ProviderId, string Code, string DisplayName, string ProviderModelName,
    string ModelKind, int? ContextWindow, int? MaxOutputTokens, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelUsage(string ProviderCode, string ModelCode, string DisplayName, long Requests,
    long Succeeded, long Failed);
public sealed record AiTenantUsage(Guid TenantId, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd,
    long AnalysesUsed, long AnalysesLimit, long AnalysesRemaining, long Succeeded, long Failed,
    long? ChatQuestionsUsed = null);

public sealed record AiModelConnectionRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode);
public sealed record AiConnectionResponse(bool Success, string Code, string ProviderCode, string? ModelCode, bool? ModelAvailable, DateTimeOffset CheckedAt,
    bool? ModelKindSupported = null);
public sealed record AiAvailableModelsResponse(bool Success, string Code, string ProviderCode, IReadOnlyList<string>? Models);
public sealed record AiStatistics(IReadOnlyList<AiModelUsage> Models);
// Super Admin choices with a business meaning. Generation budgets are owned by ai-service configuration.
public sealed record AiUsageConfiguration(
    string AnswerStyle, int QuestionMaxChars,
    bool CacheEnabled, int CacheSeconds, int MaxFailovers, int MatchingRequestsPerCompanyMinute, int ModelMaxConcurrency);
// Read-only generation budgets reported by ai-service.
public sealed record AiServerLimits(
    int ChatOutputTokens, int SummaryOutputTokens, int MatchingOutputTokens, int EngagementOutputTokens,
    int DialogueOutputTokens, int PlanningOutputTokens, int ClarificationOutputTokens, int ContextMaxChars, int HistoryMaxChars);
public sealed record AiUsagePolicyRequest(Guid RequestId, [Range(0, int.MaxValue)] int ExpectedVersion,
    [Required] AiUsageConfiguration Configuration);
public sealed record AiUsagePolicyCommand(Guid RequestId, Guid ActorAccountId, int ExpectedVersion,
    AiUsageConfiguration Configuration);
public sealed record AiUsagePolicyRevision(int Version, AiUsageConfiguration Configuration, Guid? ActorAccountId,
    DateTimeOffset? CreatedAt);
public sealed record AiUsagePolicyResponse(AiUsagePolicyRevision Current,
    string? LimitRule = null, string? Source = null, bool Duplicate = false, AiServerLimits? ServerLimits = null);
public sealed record AiDeletionResponse(bool Deleted);
public interface IAiAdministrationDeletionGuard
{
    Task<bool> IsReferencedAsync(string providerCode, string? modelCode, CancellationToken ct);
}
public enum AiAdminOperation { Statistics, TestProvider, TestModel, Providers, PutProvider, Models, PutModel, TenantUsage, DeleteProvider, DeleteModel, AvailableModels, UsagePolicy, PutUsagePolicy }
public interface IAiAdministrationClient
{
    Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct);
}
public sealed class AiAdministrationFailure(int status, string code) : Exception("AI administration request failed.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
