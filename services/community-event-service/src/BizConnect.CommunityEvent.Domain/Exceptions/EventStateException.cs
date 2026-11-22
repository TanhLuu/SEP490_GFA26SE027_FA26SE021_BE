namespace BizConnect.CommunityEvent.Domain.Exceptions;
public sealed class EventStateException(string message = "Event operation conflicts with current state.") : Exception(message);
