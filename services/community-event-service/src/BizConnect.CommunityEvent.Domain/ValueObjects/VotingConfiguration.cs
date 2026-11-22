using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record VotingConfiguration(string Title, string? Description, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, VotingResultVisibility ResultVisibility, string DecisionRule, decimal? ThresholdPercent, IReadOnlyList<VotingOptionInput>? Options, decimal? MinimumTurnoutPercent = 50m);
