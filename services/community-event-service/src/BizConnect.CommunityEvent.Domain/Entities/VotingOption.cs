using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VotingOption
{
    private VotingOption()
    {
    }

    public Guid VotingOptionId { get; private set; }
    public Guid VotingSessionId { get; private set; }
    public string OptionText { get; private set; } = null!;
    public int SortOrder { get; private set; }

    internal static VotingOption Create(Guid sessionId, VotingOptionInput input)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.OptionText) || input.OptionText.Trim().Length > 500 || input.SortOrder < 0)
            throw new InputValidationException("VOTING_OPTION_INVALID", "options");
        InputValidation.Text(input.OptionText, 500, "options", required: true);
        return new()
        {
            VotingOptionId = Guid.NewGuid(),
            VotingSessionId = sessionId,
            OptionText = input.OptionText.Trim(),
            SortOrder = input.SortOrder
        };
    }
}
