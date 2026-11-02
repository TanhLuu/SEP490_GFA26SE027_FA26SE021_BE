using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VotingSession
{
    private readonly List<VotingOption> _options = [];
    private VotingSession()
    {
    }

    public Guid VotingSessionId { get; private set; }
    public Guid TenantId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public VotingSessionStatus Status { get; private set; } = VotingSessionStatus.DRAFT;
    public DateTimeOffset OpensAt { get; private set; }
    public DateTimeOffset ClosesAt { get; private set; }
    public VotingResultVisibility ResultVisibility { get; private set; }
    public string DecisionRule { get; private set; } = null!;
    public decimal? ThresholdPercent { get; private set; }
    public decimal? MinimumTurnoutPercent { get; private set; }
    public DateTimeOffset? EligibilitySnapshottedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<VotingOption> Options => _options.AsReadOnly();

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
        session.Update(config);
        return session;
    }

    public void EnsureDraft()
    {
        if (Status != VotingSessionStatus.DRAFT)
            throw new VotingStateException("Voting configuration is frozen.");
    }

    public void Update(VotingConfiguration config)
    {
        EnsureDraft();
        ArgumentNullException.ThrowIfNull(config);
        InputValidation.Text(config.Title, 250, "title", required: true);
        if (string.IsNullOrWhiteSpace(config.Title) || config.Title.Trim().Length > 250)
            throw new InputValidationException("COMMUNITY_TEXT_INVALID", "title");
        if (config.OpensAt >= config.ClosesAt)
            throw new InputValidationException("VOTING_TIME_INVALID", "closesAt");
        if (config.ResultVisibility is not (VotingResultVisibility.INTERNAL_ONLY or VotingResultVisibility.PUBLISHED_AFTER_CLOSE))
            throw new InputValidationException("VOTING_VISIBILITY_INVALID", "resultVisibility");
        InputValidation.Text(config.Description, 10000, "description", multiline: true);
        ValidateDecision(config.DecisionRule, config.ThresholdPercent);
        if (config.MinimumTurnoutPercent is <= 0 or > 100 || config.MinimumTurnoutPercent is { } minimum && decimal.Round(minimum, 2) != minimum)
            throw new InputValidationException("VOTING_TURNOUT_INVALID", "minimumTurnoutPercent");
        if (config.Options?.Count > 100)
            throw new ArgumentException("At most 100 options are supported.");
        var options = (config.Options ?? []).Select(o => VotingOption.Create(VotingSessionId, o)).ToArray();
        InputValidation.Require(options.Select(o => o.OptionText).Distinct(StringComparer.OrdinalIgnoreCase).Count() == options.Length, "VOTING_OPTIONS_DUPLICATE", "options");
        Title = config.Title.Trim();
        Description = config.Description;
        OpensAt = config.OpensAt.ToUniversalTime();
        ClosesAt = config.ClosesAt.ToUniversalTime();
        ResultVisibility = config.ResultVisibility;
        DecisionRule = config.DecisionRule;
        ThresholdPercent = config.ThresholdPercent;
        MinimumTurnoutPercent = config.MinimumTurnoutPercent;
        _options.Clear();
        _options.AddRange(options);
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

    public void EnsureCanOpen()
    {
        EnsureDraft();
        if (_options.Count < 2)
            throw new VotingStateException("At least two options are required.");
        InputValidation.Require(_options.Select(o => o.OptionText.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == _options.Count, "VOTING_OPTIONS_DUPLICATE", "options");
    }

    public IReadOnlyList<VoteEligibility> Open(IEnumerable<Guid> memberships, DateTimeOffset now)
    {
        EnsureCanOpen();
        if (now >= ClosesAt)
            throw new VotingStateException("Voting window has ended.");
        var snapshot = memberships.Distinct().Select(id => VoteEligibility.Create(VotingSessionId, id, now)).ToArray();
        Status = VotingSessionStatus.OPEN;
        EligibilitySnapshottedAt = now.ToUniversalTime();
        return snapshot;
    }

    public void Close(DateTimeOffset now)
    {
        if (Status != VotingSessionStatus.OPEN)
            throw new VotingStateException("Only OPEN sessions may close.");
        Status = VotingSessionStatus.CLOSED;
        ClosedAt = now.ToUniversalTime();
    }

    public void Cancel()
    {
        if (Status is not (VotingSessionStatus.DRAFT or VotingSessionStatus.OPEN))
            throw new VotingStateException("Session cannot be cancelled.");
        Status = VotingSessionStatus.CANCELLED;
    }

    public void Publish(DateTimeOffset now)
    {
        if (Status != VotingSessionStatus.CLOSED || ResultVisibility != VotingResultVisibility.PUBLISHED_AFTER_CLOSE || PublishedAt is not null)
            throw new VotingStateException("Results cannot be published.");
        PublishedAt = now.ToUniversalTime();
    }

    public void ValidateCast(Guid optionId, DateTimeOffset now)
    {
        if (Status != VotingSessionStatus.OPEN || now < OpensAt || now >= ClosesAt)
            throw new VotingStateException("Voting is not open at this time.");
        if (!_options.Any(o => o.VotingOptionId == optionId))
            throw new ArgumentException("Invalid voting option.");
    }
}
