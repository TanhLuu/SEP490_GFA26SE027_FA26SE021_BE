namespace BizConnect.CommunityEvent.Domain.Exceptions;
/// <summary><paramref name="code"/> names the rule for the client when it is one people should be told about.</summary>
public sealed class EventStateException(string message = "Event operation conflicts with current state.", string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}
