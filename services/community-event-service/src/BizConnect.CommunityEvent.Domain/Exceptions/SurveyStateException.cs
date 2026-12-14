namespace BizConnect.CommunityEvent.Domain.Exceptions;
public sealed class SurveyStateException(string? code = null) : Exception("Survey operation conflicts with current state.")
{
    public string? Code { get; } = code;
}
