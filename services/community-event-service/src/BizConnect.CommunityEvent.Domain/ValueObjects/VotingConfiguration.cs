using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record VotingConfiguration(string Title, string? Description, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, VotingResultVisibility ResultVisibility, string DecisionRule, decimal? ThresholdPercent, IReadOnlyList<VotingOptionInput>? Options, decimal? MinimumTurnoutPercent = 50m);
