namespace BizConnect.CommunityEvent.Domain.Exceptions;
public sealed class VotingStateException(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}
