namespace BizConnect.IAM.Application.Common;

public enum ErrorKind { Validation, NotFound, Conflict, Unauthorized, Forbidden, Locked, Unavailable }

public sealed class IamException(string code, ErrorKind kind = ErrorKind.Validation)
    : Exception(code)
{
    public string Code { get; } = code;
    public ErrorKind Kind { get; } = kind;
}
