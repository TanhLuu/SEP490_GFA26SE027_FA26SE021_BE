namespace BizConnect.B2BNetworking.Domain;

public sealed class OutcomeRuleViolation(string code) : Exception(code);
public static class OutcomePolicy
{
    public static readonly string[] Types = ["FOLLOW_UP", "POTENTIAL_PARTNER", "INTRODUCED", "NOT_SUITABLE", "OTHER"];
    public static readonly string[] Responses = ["CONFIRMED", "DISPUTED", "ACKNOWLEDGED"];
    public static bool Bilateral(Guid reporter, Guid companyA, Guid companyB, IEnumerable<OutcomeConfirmation> confirmations) =>
        confirmations.Any(x => x.CompanyId == (reporter == companyA ? companyB : companyA) && x.Status == "CONFIRMED");
    public static string? Text(string? text)
    {
        if (text?.Length > 10000) throw new OutcomeRuleViolation("OUTCOME_TEXT_TOO_LONG");
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
public sealed class ConnectionOutcome
{
    private ConnectionOutcome() { }
    public Guid ConnectionOutcomeId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public Guid ReportedByCompanyId { get; private set; }
    public string OutcomeType { get; private set; } = "";
    public string? Summary { get; private set; }
    public DateTimeOffset ReportedAt { get; private set; }
    public static ConnectionOutcome Report(Guid connection, Guid company, string type, string? summary, DateTimeOffset now)
    {
        if (connection == Guid.Empty || company == Guid.Empty || !OutcomePolicy.Types.Contains(type))
            throw new OutcomeRuleViolation("INVALID_CONNECTION_OUTCOME");
        return new()
        {
            ConnectionOutcomeId = Guid.NewGuid(),
            ConnectionId = connection,
            ReportedByCompanyId = company,
            OutcomeType = type,
            Summary = OutcomePolicy.Text(summary),
            ReportedAt = now.ToUniversalTime()
        };
    }
}
public sealed class OutcomeConfirmation
{
    private OutcomeConfirmation() { }
    public Guid OutcomeConfirmationId { get; private set; }
    public Guid ConnectionOutcomeId { get; private set; }
    public Guid CompanyId { get; private set; }
    public string Status { get; private set; } = "";
    public string? Comment { get; private set; }
    public DateTimeOffset ConfirmedAt { get; private set; }
    public static OutcomeConfirmation Respond(Guid outcome, Guid company, string status, string? comment, DateTimeOffset now)
    {
        if (outcome == Guid.Empty || company == Guid.Empty || !OutcomePolicy.Responses.Contains(status))
            throw new OutcomeRuleViolation("INVALID_OUTCOME_RESPONSE");
        var cleaned = OutcomePolicy.Text(comment);
        if (status == "DISPUTED" && cleaned is null) throw new OutcomeRuleViolation("OUTCOME_DISPUTE_COMMENT_REQUIRED");
        return new()
        {
            OutcomeConfirmationId = Guid.NewGuid(),
            ConnectionOutcomeId = outcome,
            CompanyId = company,
            Status = status,
            Comment = cleaned,
            ConfirmedAt = now.ToUniversalTime()
        };
    }
}

