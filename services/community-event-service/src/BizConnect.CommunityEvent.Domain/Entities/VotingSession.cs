using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VotingSession
{
    internal readonly List<VotingOption> _options = [];
    public Guid VotingSessionId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public VotingSessionStatus Status { get; set; } = VotingSessionStatus.DRAFT;
    public DateTimeOffset OpensAt { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    public VotingResultVisibility ResultVisibility { get; set; }
    public string DecisionRule { get; set; } = null!;
    public decimal? ThresholdPercent { get; set; }
    public decimal? MinimumTurnoutPercent { get; set; }
    public DateTimeOffset? EligibilitySnapshottedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    /// <summary>Why an open session was cancelled; voters are told.</summary>
    public string? CancellationReason { get; set; }
    /// <summary>Why the session was closed before its closing time; voters are told.</summary>
    public string? CloseReason { get; set; }
    /// <summary>When voters who had not voted were reminded, one day before the close.</summary>
    public DateTimeOffset? ReminderSentAt { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public IReadOnlyCollection<VotingOption> Options => _options.AsReadOnly();
}
