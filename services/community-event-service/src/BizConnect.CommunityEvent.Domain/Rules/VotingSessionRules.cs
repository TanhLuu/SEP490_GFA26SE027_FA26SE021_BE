using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class VotingSessionRules
{
    public static VotingSession Create(Guid tenantId, Guid actorId, VotingConfiguration config, DateTimeOffset now)
    {
        if (tenantId == Guid.Empty || actorId == Guid.Empty)
            throw new ArgumentException("Valid identifiers are required.");
        var session = new VotingSession
        {
            VotingSessionId = Guid.NewGuid(),
            TenantId = tenantId,
            CreatedByAccountId = actorId,
            CreatedAt = now.ToUniversalTime()
        };
        VotingSessionRules.Update(session, config);
        return session;
    }

    public static void EnsureDraft(VotingSession entity)
    {
        if (entity.Status != VotingSessionStatus.DRAFT)
            throw new VotingStateException("Voting configuration is frozen.");
    }

    public static void Update(VotingSession entity, VotingConfiguration config)
    {
        VotingSessionRules.EnsureDraft(entity);
        ArgumentNullException.ThrowIfNull(config);
        InputValidation.Text(config.Title, 250, "title", required: true);
        if (string.IsNullOrWhiteSpace(config.Title) || config.Title.Trim().Length > 250)
            throw new InputValidationException("COMMUNITY_TEXT_INVALID", "title");
        if (config.OpensAt >= config.ClosesAt)
            throw new InputValidationException("VOTING_TIME_INVALID", "closesAt");
        if (config.ResultVisibility is not (VotingResultVisibility.INTERNAL_ONLY or VotingResultVisibility.PUBLISHED_AFTER_CLOSE))
            throw new InputValidationException("VOTING_VISIBILITY_INVALID", "resultVisibility");
        InputValidation.Text(config.Description, 10000, "description", multiline: true);
        VotingSessionRules.ValidateDecision(config.DecisionRule, config.ThresholdPercent);
        if (config.MinimumTurnoutPercent is <= 0 or > 100 || config.MinimumTurnoutPercent is { } minimum && decimal.Round(minimum, 2) != minimum)
            throw new InputValidationException("VOTING_TURNOUT_INVALID", "minimumTurnoutPercent");
        if (config.Options?.Count > 100)
            throw new ArgumentException("At most 100 options are supported.");
        var options = (config.Options ?? []).Select(o => VotingOptionRules.Create(entity.VotingSessionId, o)).ToArray();
        InputValidation.Require(options.Select(o => o.OptionText).Distinct(StringComparer.OrdinalIgnoreCase).Count() == options.Length, "VOTING_OPTIONS_DUPLICATE", "options");
        entity.Title = config.Title.Trim();
        entity.Description = config.Description;
        entity.OpensAt = config.OpensAt.ToUniversalTime();
        entity.ClosesAt = config.ClosesAt.ToUniversalTime();
        entity.ResultVisibility = config.ResultVisibility;
        entity.DecisionRule = config.DecisionRule;
        entity.ThresholdPercent = config.ThresholdPercent;
        entity.MinimumTurnoutPercent = config.MinimumTurnoutPercent;
        entity._options.Clear();
        entity._options.AddRange(options);
    }

    public static void ValidateDecision(string rule, decimal? threshold)
    {
        if (rule is not ("NONE" or "HIGHEST_VOTES" or "SIMPLE_MAJORITY" or "SUPERMAJORITY_PERCENT"))
            throw new InputValidationException("VOTING_DECISION_INVALID", "decisionRule");
        if (rule == "SUPERMAJORITY_PERCENT")
        {
            if (threshold is null or <= 0 or > 100 || decimal.Round(threshold.Value, 2) != threshold)
                throw new InputValidationException("VOTING_THRESHOLD_INVALID", "thresholdPercent");
        }
        else if (threshold is not null)
            throw new ArgumentException("This decision rule does not accept a threshold.");
    }

    public static void EnsureCanOpen(VotingSession entity)
    {
        VotingSessionRules.EnsureDraft(entity);
        if (entity._options.Count < 2)
            throw new VotingStateException("At least two options are required.");
        InputValidation.Require(entity._options.Select(o => o.OptionText.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == entity._options.Count, "VOTING_OPTIONS_DUPLICATE", "options");
    }

    /// <summary>Opening locks the configuration. The voter list is taken at the start time: right away when the session has
    /// already started, otherwise by the lifecycle sweep at <see cref="VotingSession.OpensAt"/> (memberships are then ignored).</summary>
    public static IReadOnlyList<VoteEligibility> Open(VotingSession entity, IEnumerable<Guid>? memberships, DateTimeOffset now)
    {
        VotingSessionRules.EnsureCanOpen(entity);
        // A draft past its closing time needs new times before it can open.
        InputValidation.Require(now < entity.ClosesAt, "COMMUNITY_TIME_EXPIRED", "closesAt");
        entity.Status = VotingSessionStatus.OPEN;
        // Without a resolved list (opened ahead of the start) the sweep takes it at the start time.
        return memberships is not null && SnapshotDue(entity, now) ? Snapshot(entity, memberships, now) : [];
    }

    public static VotingPhase Phase(VotingSession entity, DateTimeOffset now) =>
        Phase(entity.Status, entity.OpensAt, entity.EligibilitySnapshottedAt, now);

    /// <summary>The single place that turns the stored lifecycle and times into what the session means at <paramref name="now"/>.
    /// The closing time is not part of it: clients stop taking votes at closesAt and the sweep closes the session moments later.</summary>
    public static VotingPhase Phase(VotingSessionStatus status, DateTimeOffset opensAt, DateTimeOffset? eligibilitySnapshottedAt, DateTimeOffset now) => status switch
    {
        VotingSessionStatus.DRAFT => VotingPhase.DRAFT,
        VotingSessionStatus.CLOSED => VotingPhase.CLOSED,
        VotingSessionStatus.CANCELLED => VotingPhase.CANCELLED,
        _ when now < opensAt => VotingPhase.SCHEDULED,
        _ when eligibilitySnapshottedAt is null => VotingPhase.PREPARING,
        _ => VotingPhase.VOTING
    };

    /// <summary>Records a failed attempt to take the voter list; ignored once the list is taken or the session has ended.</summary>
    public static void RecordSnapshotFailure(VotingSession entity, string code, DateTimeOffset at)
    {
        if (entity.Status != VotingSessionStatus.OPEN || entity.EligibilitySnapshottedAt is not null)
            return;
        entity.EligibilitySnapshotFailures++;
        entity.EligibilitySnapshotFailedAt = at;
        entity.EligibilitySnapshotError = code;
    }

    /// <summary>An open session that has reached its start time and has no voter list yet.</summary>
    public static bool SnapshotDue(VotingSession entity, DateTimeOffset now) =>
        entity.Status == VotingSessionStatus.OPEN && entity.EligibilitySnapshottedAt is null && now >= entity.OpensAt && now < entity.ClosesAt;

    /// <summary>Takes the voter list once, at the start time: every company with a valid membership at that moment.</summary>
    /// <param name="takenAt">When the association was last known not to have been interrupted, if earlier than
    /// <paramref name="now"/>: an interruption after it still counts (see <see cref="Interrupted"/>).</param>
    public static IReadOnlyList<VoteEligibility> Snapshot(VotingSession entity, IEnumerable<Guid> memberships, DateTimeOffset now, DateTimeOffset? takenAt = null)
    {
        if (!SnapshotDue(entity, now))
            throw new VotingStateException("The voter list has already been taken or the session has not started.");
        var at = takenAt ?? now;
        var snapshot = memberships.Distinct().Select(id => VoteEligibilityRules.Create(entity.VotingSessionId, id, at)).ToArray();
        entity.EligibilitySnapshottedAt = at.ToUniversalTime();
        return snapshot;
    }

    public static void Close(VotingSession entity, DateTimeOffset now)
    {
        if (entity.Status != VotingSessionStatus.OPEN)
            throw new VotingStateException("Only OPEN sessions may close.");
        if (entity.EligibilitySnapshottedAt is null)
            throw new VotingStateException("No voter list was taken.", "VOTING_ELIGIBILITY_NOT_READY");
        entity.Status = VotingSessionStatus.CLOSED;
        entity.ClosedAt = now.ToUniversalTime();
        // Results shared with voters are published with the close; there is no separate publish step.
        if (entity.ResultVisibility == VotingResultVisibility.PUBLISHED_AFTER_CLOSE)
            entity.PublishedAt = entity.ClosedAt;
    }

    /// <summary>The organizer ends voting before its closing time: a reason is required and voters are told.</summary>
    public static void CloseEarly(VotingSession entity, string? reason, DateTimeOffset now)
    {
        if (entity.Status != VotingSessionStatus.OPEN)
            throw new VotingStateException("Only OPEN sessions may close.");
        // Before the start nobody can vote yet: such a session is cancelled, not closed.
        if (now < entity.OpensAt)
            throw new VotingStateException("Voting has not started.");
        if (now < entity.ClosesAt)
            entity.CloseReason = InputValidation.Text(reason, 500, "reason", required: true, multiline: true);
        Close(entity, now);
    }

    public const string MissedStartReason = "Hệ thống chưa chốt được danh sách cử tri trước giờ đóng nên phiên biểu quyết được hủy tự động; không có kết quả.";

    /// <summary>An open session that reached its closing time without a voter list: nobody could vote, so it has no result.</summary>
    public static bool MissedStart(VotingSession entity, DateTimeOffset now) =>
        entity.Status == VotingSessionStatus.OPEN && entity.EligibilitySnapshottedAt is null && now >= entity.ClosesAt;

    /// <summary>Cancels a session that missed its start (see <see cref="MissedStart"/>) with the system reason.</summary>
    public static void CancelMissedStart(VotingSession entity, DateTimeOffset now)
    {
        if (!MissedStart(entity, now))
            throw new VotingStateException("The session took its voter list or is not open.");
        entity.CancellationReason = MissedStartReason;
        entity.Status = VotingSessionStatus.CANCELLED;
    }

    public const string SuspendedReason = "Hiệp hội bị tạm đình chỉ nên phiên biểu quyết được hủy tự động; không có kết quả.";

    /// <summary>A started session whose voting time overlaps a period in which the association did not operate
    /// (<paramref name="to"/> is null while it lasts). A draft opened late starts when its voter list is taken.</summary>
    public static bool Interrupted(VotingSession entity, DateTimeOffset from, DateTimeOffset? to, DateTimeOffset now)
    {
        var startedAt = entity.EligibilitySnapshottedAt > entity.OpensAt ? entity.EligibilitySnapshottedAt.Value : entity.OpensAt;
        return entity.Status == VotingSessionStatus.OPEN && now >= entity.OpensAt && from < entity.ClosesAt && (to is null || to > startedAt);
    }

    /// <summary>An open session needs a reason to cancel. Ballots already cast stay on record; results are never published.</summary>
    public static void Cancel(VotingSession entity, string? reason = null)
    {
        if (entity.Status is not (VotingSessionStatus.DRAFT or VotingSessionStatus.OPEN))
            throw new VotingStateException("Session cannot be cancelled.");
        entity.CancellationReason = InputValidation.Text(reason, 500, "reason", required: entity.Status == VotingSessionStatus.OPEN, multiline: true);
        entity.Status = VotingSessionStatus.CANCELLED;
    }

    public static void ValidateCast(VotingSession entity, Guid optionId, DateTimeOffset now)
    {
        if (entity.Status != VotingSessionStatus.OPEN || now < entity.OpensAt || now >= entity.ClosesAt)
            throw new VotingStateException("Voting is not open at this time.");
        if (!entity._options.Any(o => o.VotingOptionId == optionId))
            throw new ArgumentException("Invalid voting option.");
    }
}
