using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record VotingOptionInput(string OptionText, int SortOrder = 0);
