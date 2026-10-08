using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.Outcomes;

public static class OutcomeAccess
{
    public static void RequireParticipant(ICurrentActor actor, Guid company, Connection connection)
    {
        NetworkingExecution.Owner(actor, company);
        if (connection.CompanyAId != company && connection.CompanyBId != company)
            throw new RequestFailure(403, "OUTCOME_CONNECTION_PARTICIPANT_REQUIRED");
    }
    public static void RequireReportable(Connection connection)
    {
        if (connection.Status is not ("CONNECTED" or "CLOSED")) throw new RequestFailure(409, "OUTCOME_CONNECTION_STATE_NOT_ALLOWED");
    }
}
public interface IOutcomeUnitOfWork { Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct); }
public sealed record OutcomeConfirmationView(Guid OutcomeConfirmationId, Guid ConnectionOutcomeId, Guid CompanyId,
    string Status, string? Comment, DateTimeOffset ConfirmedAt)
{
    public static OutcomeConfirmationView From(OutcomeConfirmation x) => new(x.OutcomeConfirmationId, x.ConnectionOutcomeId, x.CompanyId, x.Status, x.Comment, x.ConfirmedAt);
}
public sealed record OutcomeView(Guid ConnectionOutcomeId, Guid ConnectionId, Guid ReportedByCompanyId, string OutcomeType,
    string? Summary, DateTimeOffset ReportedAt, IReadOnlyList<OutcomeConfirmationView> Confirmations,
    string? CounterpartyConfirmationStatus, bool IsBilaterallyConfirmed);
public interface IOutcomeRepository
{
    Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct);
    Task<ConnectionOutcome?> GetAsync(Guid company, Guid id, CancellationToken ct);
    Task<bool> HasResponseAsync(Guid outcome, Guid company, CancellationToken ct);
    void Add(ConnectionOutcome outcome);
    void Add(OutcomeConfirmation confirmation);
    Task<OutcomeView?> DetailAsync(Guid company, Guid id, CancellationToken ct);
    Task<PagedResult<OutcomeView>> ListAsync(Guid company, Guid connection, int page, int size, CancellationToken ct);
}
public static class OutcomeExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (OutcomeRuleViolation e) { throw new RequestFailure(400, e.Message); }
    }
}
public sealed record OutcomeReportedV1(Guid ConnectionOutcomeId, Guid ConnectionId, Guid ReportedByCompanyId, string OutcomeType, DateTimeOffset ReportedAt);
public sealed record OutcomeResponseV1(Guid OutcomeConfirmationId, Guid ConnectionOutcomeId, Guid CompanyId, string Status, DateTimeOffset ConfirmedAt);

