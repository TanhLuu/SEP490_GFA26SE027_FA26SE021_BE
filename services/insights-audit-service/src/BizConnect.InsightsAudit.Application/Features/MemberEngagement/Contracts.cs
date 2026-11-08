using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record EngagementMember(Guid TenantId, Guid CompanyId, Guid MembershipId);
public sealed record EngagementMemberPage(IReadOnlyList<EngagementMember> Items, Guid? Next);
public sealed record EngagementMemberContext(string? CompanyName,IReadOnlyList<string> Industries,int? ActiveSellPosts,
    int? OverdueInvoices,DateTimeOffset? OldestDueAt,DateTimeOffset CapturedAt);
public sealed record MembershipRenewalFact(string Status, DateTimeOffset? EndsAt, bool Renewed);

/// <summary>Current members of the association, read from Company-Membership.</summary>
public interface IEngagementTenantMembers { Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenant,CancellationToken ct); }

public interface IEngagementRiskStore
{
    Task<EngagementDashboardPage> RisksAsync(Guid tenant, int page, int size, CancellationToken ct, IReadOnlyList<EngagementMember>? roster = null,
        EngagementQuery? query = null);
}

public sealed record EngagementNarrativeView(Guid AnalysisId, string EngagementLevel, string RationaleText, bool Duplicate,
    RationaleSource Source = RationaleSource.AI, MemberAssessment? Assessment = null, MemberAssessmentFacts? Facts = null);
public sealed record EngagementNarrativePreparation(string InteractionSummaryJson, string SubjectVersion, string ExpectedLevel);

/// <summary>The AI service call that turns prepared member facts into observations and suggestions.</summary>
public interface IEngagementNarrative
{
    Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct);
}

public sealed record EngagementNarrativeJobView(Guid JobId, Guid TenantId, Guid CompanyId, EngagementJobStatus Status,
    DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
    int RetryAfterSeconds, EngagementNarrativeView? Result, string? ErrorCode, bool RequiresFinancialRead = false);

public interface IEngagementNarrativeJobs
{
    Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null);
    Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct);
    Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct);
    Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct);
    Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct);
    Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct);
    /// <summary>Puts a leased job back for a later attempt without spending one of its recovery attempts.
    /// False when the lease was lost or the job has waited longer than <paramref name="maxWait"/>.</summary>
    Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct);
}
