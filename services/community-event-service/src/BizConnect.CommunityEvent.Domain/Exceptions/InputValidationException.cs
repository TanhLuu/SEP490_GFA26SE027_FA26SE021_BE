namespace BizConnect.CommunityEvent.Domain.Exceptions;
public sealed class InputValidationException(string code, string field) : ArgumentException(code)
{
    public string Code { get; } = code;
    public string Field { get; } = field;
}
