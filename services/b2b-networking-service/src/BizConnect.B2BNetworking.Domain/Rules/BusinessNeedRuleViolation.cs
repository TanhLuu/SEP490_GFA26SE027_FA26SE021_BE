
namespace BizConnect.B2BNetworking.Domain.Rules;

public sealed class BusinessNeedRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}
