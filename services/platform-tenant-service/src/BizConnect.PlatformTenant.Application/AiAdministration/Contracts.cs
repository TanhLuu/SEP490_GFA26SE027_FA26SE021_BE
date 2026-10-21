using System.ComponentModel.DataAnnotations;

namespace BizConnect.PlatformTenant.Application.AiAdministration;

// AdapterType is validated against the AI Service adapter registry (GET adapters);
// Platform only enforces the code shape. ApiKey is write-only and never echoed.
public sealed record AiProviderRequest(
    [Required, StringLength(128)] string DisplayName,
    [Required, RegularExpression("LOCAL|REMOTE")] string ProviderKind,
    [Required, RegularExpression("^[A-Z0-9_]{1,32}$")] string AdapterType,
    [Required, StringLength(512)] string BaseUrl,
    [StringLength(4096, MinimumLength = 1)] string? ApiKey,
    bool ClearApiKey,
    bool IsEnabled)
{
    public override string ToString() =>
        $"AiProviderRequest {{ DisplayName = {DisplayName}, ProviderKind = {ProviderKind}, AdapterType = {AdapterType}, ApiKey = {(ApiKey is null ? "null" : "[redacted]")}, ClearApiKey = {ClearApiKey}, IsEnabled = {IsEnabled} }}";
}
public sealed record AiAdapterResponse(string Code, string DisplayName, string? DefaultBaseUrl, bool RequiresApiKey,
    bool SupportsStructuredOutput, bool SupportsModelList, bool SupportsEmbeddings = false);
public sealed record AiEntitlementResyncResponse(int Sent, int Failed = 0);
public sealed record AiModelRequest(
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode,
    [Required, StringLength(128)] string DisplayName,
    [Required, StringLength(128)] string ProviderModelName,
    [Required, RegularExpression("CHAT|EMBEDDING")] string ModelKind,
    [Range(1, int.MaxValue)] int? ContextWindow,
    [Range(1, int.MaxValue)] int? MaxOutputTokens,
    bool IsEnabled);
public sealed record AiProviderResponse(Guid Id, string Code, string DisplayName, string ProviderKind, string AdapterType,
    string BaseUrl, bool CredentialConfigured, DateTimeOffset? CredentialUpdatedAt, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelResponse(Guid Id, Guid ProviderId, string Code, string DisplayName, string ProviderModelName,
    string ModelKind, int? ContextWindow, int? MaxOutputTokens, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiEffectiveModelLimits(string ProviderCode, string ModelCode, int? ModelMaxOutputTokens, int Chat, int Summary, int Matching, int Engagement, string? InputEstimation = null);
public sealed record AiEffectiveLimits(int PolicyVersion, int? PackageMaxOutputTokens, IReadOnlyList<AiEffectiveModelLimits> Models);
public sealed record AiTenantModelPolicy(Guid TenantId, IReadOnlyList<BizConnect.PlatformTenant.Domain.Entities.PlanAiModel>? AiModels, Guid? SourcePlanVersionId, DateTimeOffset? EffectiveUntil, BizConnect.PlatformTenant.Application.Tenants.PackageAiTokenPolicy? AiTokenPolicy = null, AiEffectiveLimits? EffectiveLimits = null);
public sealed record AiTokenPeriod(DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, long? Budget, long UsedTokens,
    long ReservedTokens, long? RemainingTokens, bool Unlimited, DateTimeOffset ResetAt);
public sealed record AiModelUsage(string ProviderCode, string ModelCode, string DisplayName, long Requests,
    long Succeeded, long Failed, long InputTokens, long OutputTokens, long TotalTokens);
public sealed record AiTokenUsage(Guid TenantId, AiTokenPeriod Daily, AiTokenPeriod Monthly,
    bool PolicyConfigured = false, IReadOnlyList<AiModelUsage>? Models = null, long AccountedTokensAllTime = 0);

public sealed record AiModelConnectionRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode);
public sealed record AiConnectionResponse(bool Success, string Code, string ProviderCode, string? ModelCode, bool? ModelAvailable, DateTimeOffset CheckedAt,
    bool? ModelKindSupported = null);
public sealed record AiAvailableModelsResponse(bool Success, string Code, string ProviderCode, IReadOnlyList<string>? Models);
public sealed record AiCapabilityUsage(string Capability, long Requests, long CacheHits, long EvidenceAnswers,
    long Truncated, long Failed, long InputTokens, long OutputTokens, long AverageLatencyMs, long ProviderAttempts);
public sealed record AiStatistics(IReadOnlyList<AiModelUsage> Models, long AccountedTokensAllTime, IReadOnlyList<AiCapabilityUsage>? Capabilities = null);
public sealed record AiUsageConfiguration(
    [Required, RegularExpression("CONCISE|STANDARD|DETAILED")] string AnswerStyle,
    [Range(128, 4096)] int ChatOutputTokens, [Range(128, 4096)] int SummaryOutputTokens,
    [Range(128, 2048)] int MatchingOutputTokens, [Range(128, 4096)] int EngagementOutputTokens,
    [Range(1024, 12000)] int ContextMaxChars, [Range(0, 8000)] int HistoryMaxChars,
    bool CacheEnabled, [Range(30, 2592000)] int CacheSeconds, [Range(0, 2)] int MaxFailovers);
public sealed record AiUsagePolicyRequest(Guid RequestId, [Range(0, int.MaxValue)] int ExpectedVersion,
    AiUsageConfiguration? Configuration, [Range(1, int.MaxValue)] int? RestoreVersion);
public sealed record AiUsagePolicyCommand(Guid RequestId, Guid ActorAccountId, int ExpectedVersion,
    AiUsageConfiguration? Configuration, int? RestoreVersion);
public sealed record AiUsagePolicyRevision(int Version, AiUsageConfiguration Configuration, Guid? ActorAccountId,
    DateTimeOffset? CreatedAt, int? RestoredFrom);
public sealed record AiUsagePolicyResponse(AiUsagePolicyRevision Current, IReadOnlyList<AiUsagePolicyRevision>? History = null,
    string? LimitRule = null, string? Source = null, bool Duplicate = false);
public sealed record AiDeletionResponse(bool Deleted);
public sealed record AiTokenResetRequest([Required, RegularExpression("DAILY|MONTHLY|BOTH")] string PeriodKind, Guid RequestId);
public sealed record AiTokenResetCommandBody(string PeriodKind, Guid RequestId, Guid ActorAccountId, Guid? TenantId);
public sealed record AiTokenResetResponse(Guid RequestId, Guid? TenantId, string PeriodKind, int AffectedTenants,
    long ClearedTokens, DateTimeOffset ResetAt, bool Duplicate);
public interface IAiAdministrationDeletionGuard
{
    Task<bool> IsReferencedAsync(string providerCode, string? modelCode, CancellationToken ct);
}
public sealed record AiCacheStatus(bool Enabled, bool Available, long Hits, long Misses, long Writes, long Errors, long ProcessErrors, string StatisticsScope);
public sealed record AiCacheResetRequest(Guid RequestId);
public sealed record AiCacheResetCommand(Guid RequestId, Guid ActorAccountId, Guid? TenantId);
public sealed record AiCacheResetResponse(bool Cleared, Guid? TenantId, Guid RequestId);
public enum AiAdminOperation { Statistics, TenantModelPolicy, TestProvider, TestModel, Providers, PutProvider, Models, PutModel, TokenUsage, DeleteProvider, DeleteModel, Adapters, AvailableModels, ResetTokens, UsagePolicy, PutUsagePolicy, CacheStatus, ResetCache }
public interface IAiAdministrationClient
{
    Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct);
}
public sealed class AiAdministrationFailure(int status, string code) : Exception("AI administration request failed.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
