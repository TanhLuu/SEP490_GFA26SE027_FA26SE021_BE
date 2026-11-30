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

    public static IReadOnlyList<VoteEligibility> Open(VotingSession entity, IEnumerable<Guid> memberships, DateTimeOffset now)
    {
        VotingSessionRules.EnsureCanOpen(entity);
        if (now >= entity.ClosesAt)
            throw new VotingStateException("Voting window has ended.");
        var snapshot = memberships.Distinct().Select(id => VoteEligibilityRules.Create(entity.VotingSessionId, id, now)).ToArray();
        entity.Status = VotingSessionStatus.OPEN;
        entity.EligibilitySnapshottedAt = now.ToUniversalTime();
        return snapshot;
    }

    public static void Close(VotingSession entity, DateTimeOffset now)
    {
        if (entity.Status != VotingSessionStatus.OPEN)
            throw new VotingStateException("Only OPEN sessions may close.");
        entity.Status = VotingSessionStatus.CLOSED;
        entity.ClosedAt = now.ToUniversalTime();
        if (entity.ResultVisibility == VotingResultVisibility.PUBLISHED_AFTER_CLOSE)
            Publish(entity, now);
    }

    public static void Cancel(VotingSession entity)
    {
        if (entity.Status is not (VotingSessionStatus.DRAFT or VotingSessionStatus.OPEN))
            throw new VotingStateException("Session cannot be cancelled.");
        entity.Status = VotingSessionStatus.CANCELLED;
    }

    public static void Publish(VotingSession entity, DateTimeOffset now)
    {
        if (entity.Status != VotingSessionStatus.CLOSED || entity.ResultVisibility != VotingResultVisibility.PUBLISHED_AFTER_CLOSE || entity.PublishedAt is not null)
            throw new VotingStateException("Results cannot be published.");
        entity.PublishedAt = now.ToUniversalTime();
    }

    public static void ValidateCast(VotingSession entity, Guid optionId, DateTimeOffset now)
    {
        if (entity.Status != VotingSessionStatus.OPEN || now < entity.OpensAt || now >= entity.ClosesAt)
            throw new VotingStateException("Voting is not open at this time.");
        if (!entity._options.Any(o => o.VotingOptionId == optionId))
            throw new ArgumentException("Invalid voting option.");
    }
}
