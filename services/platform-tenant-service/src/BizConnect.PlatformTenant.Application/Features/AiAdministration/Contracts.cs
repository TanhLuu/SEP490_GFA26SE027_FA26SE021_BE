using System.ComponentModel.DataAnnotations;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
// Providers are self-hosted model servers reached by base URL; AI validates the address.
public sealed record AiProviderRequest([Required, StringLength(128)] string DisplayName, [Required, StringLength(512)] string BaseUrl, bool IsEnabled);
public sealed record AiModelRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode, [Required, StringLength(128)] string DisplayName, [Required, StringLength(128)] string ProviderModelName, [Required, RegularExpression("CHAT|EMBEDDING")] string ModelKind, [Range(1, int.MaxValue)] int? ContextWindow, [Range(1, int.MaxValue)] int? MaxOutputTokens, bool IsEnabled);
public sealed record AiProviderResponse(Guid Id, string Code, string DisplayName, string BaseUrl, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelResponse(Guid Id, Guid ProviderId, string Code, string DisplayName, string ProviderModelName, string ModelKind, int? ContextWindow, int? MaxOutputTokens, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelUsage(string ProviderCode, string ModelCode, string DisplayName, long Requests, long Succeeded, long Failed);
public sealed record AiTenantUsage(Guid TenantId, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, long AnalysesUsed, long AnalysesLimit, long AnalysesRemaining, long Succeeded, long Failed);
// Super Admin statistics table: one page of associations with this month's AI use (Vietnam calendar month).
public sealed record AiTenantIds(IReadOnlyList<Guid> TenantIds);
public sealed record AiTenantMonthUsage(Guid TenantId, long AnalysesUsed, long? AnalysesLimit, long Succeeded, long Failed);
public sealed record AiTenantsUsage(DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, IReadOnlyList<AiTenantMonthUsage> Tenants);
/// <summary>ChatQuestionsUsed is null when the association's member questions could not be read (Company unavailable).</summary>
public sealed record AiTenantUsageRow(Guid TenantId, string TenantCode, string LegalName, BizConnect.PlatformTenant.Domain.Enums.TenantStatus Status,
    long? ChatQuestionsUsed, long AnalysesUsed, long? AnalysesLimit, long Succeeded, long Failed);
public sealed record AiTenantUsagePage(IReadOnlyList<AiTenantUsageRow> Items, int Page, int PageSize, int TotalCount, int TotalPages,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd);
public sealed record AiModelConnectionRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode);
public sealed record AiConnectionResponse(bool Success, string Code, string ProviderCode, string? ModelCode, bool? ModelAvailable, DateTimeOffset CheckedAt, bool? ModelKindSupported = null);
public sealed record AiAvailableModelsResponse(bool Success, string Code, string ProviderCode, IReadOnlyList<string>? Models);
public sealed record AiStatistics(IReadOnlyList<AiModelUsage> Models);
// Super Admin choices with a business meaning. Generation budgets are owned by ai-service configuration.
public sealed record AiUsageConfiguration(string AnswerStyle, int QuestionMaxChars, bool CacheEnabled, int CacheSeconds, int MaxFailovers, int MatchingRequestsPerCompanyMinute, int ModelMaxConcurrency);
// Read-only generation budgets reported by ai-service.
public sealed record AiServerLimits(int ChatOutputTokens, int SummaryOutputTokens, int MatchingOutputTokens,
    int EngagementOutputTokens, int PlanningOutputTokens, int ClarificationOutputTokens, int ContextMaxChars,
    int HistoryMaxChars, int? DocumentReadMaxCalls = null, int? DocumentReadMaxChunks = null,
    int? DocumentReadOutputTokens = null, int? DocumentReadMaxCitations = null,
    int? DocumentWorkflowTimeoutSeconds = null);
public sealed record AiUsagePolicyRequest([Required] AiUsageConfiguration Configuration);
public sealed record AiUsagePolicyResponse(AiUsageConfiguration Configuration, string? LimitRule = null, string? Source = null, AiServerLimits? ServerLimits = null);
public sealed record AiDeletionResponse(bool Deleted);

// Member non-renewal classifiers (Logistic Regression / Random Forest) trained and switched by Super Admin.
public sealed record AiEngagementTrainingParameters([Range(50, 2000)] int Companies = 400, [Range(1, 10)] int ObservationsPerCompany = 5,
    [Range(1, int.MaxValue)] int Seed = 20261108, [Range(0.01, 100)] double LrC = 1, [Range(10, 500)] int RfTrees = 150,
    [Range(2, 12)] int RfMaxDepth = 6, [Range(1, 50)] int RfMinSamplesLeaf = 5,
    [Range(0.05, 0.95)] double TargetPrecision = 0.6, [Range(0.05, 0.95)] double MinimumRecall = 0.5,
    [Range(0.05, 0.95)] double MaximumFlaggedShare = 0.4);
/// <summary>SYNTHETIC trains on a simulated cohort; OBSERVED on outcomes Insights pooled from consenting associations, which the
/// server reads itself: the browser never supplies training labels.</summary>
public sealed record AiEngagementTrainRequest([Required, RegularExpression("^(SYNTHETIC|OBSERVED)$")] string Source, bool Activate,
    AiEngagementTrainingParameters? Parameters = null);
public sealed record AiEngagementTrainCommand(string Source, Guid ActorAccountId, bool Activate, AiEngagementTrainingParameters Parameters, string? Csv);
/// <summary>Null restores the threshold suggested by training.</summary>
public sealed record AiEngagementThresholdRequest([Range(0.05, 0.95)] double? Threshold);
public sealed record AiThresholdPoint(double Threshold, double Precision, double Recall, double F1, double FlaggedShare);
public sealed record AiEngagementModelResponse(Guid Id, string ModelVersion, string Source, bool Synthetic, bool IsActive,
    string SelectedAlgorithm, double Threshold, double TrainedThreshold, string ThresholdSource, IReadOnlyList<AiThresholdPoint> ThresholdCurve,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>> Metrics,
    IReadOnlyDictionary<string, double> Parameters, int TrainingRows, int PositiveRows, Guid? CreatedByAccountId, DateTimeOffset TrainedAt);
public interface IAiAdministrationDeletionGuard
{
    Task<bool> IsReferencedAsync(string providerCode, string? modelCode, CancellationToken ct);
}

public interface IAiAdministrationClient
{
    Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct);
}

public sealed record AiObservedTrainingData(string Csv, string OutcomeSource);
public interface IObservedEngagementTrainingReader
{
    Task<AiObservedTrainingData> ReadAsync(string correlation, CancellationToken ct);
}
