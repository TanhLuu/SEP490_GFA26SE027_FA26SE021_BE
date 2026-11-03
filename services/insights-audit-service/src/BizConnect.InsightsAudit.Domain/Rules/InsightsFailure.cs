namespace BizConnect.InsightsAudit.Domain.Rules;

public sealed class InsightsFailure(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
