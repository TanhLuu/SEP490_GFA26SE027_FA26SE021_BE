using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Meetings;

public sealed record ParticipantIdentity(Guid CompanyId, Guid AccountId);
public static class MeetingPolicy
{
    public static void AuthorizeCreation(ICurrentActor actor, Guid company, Connection connection)
    {
        NetworkingExecution.Owner(actor, company);
        if (company != connection.CompanyAId && company != connection.CompanyBId)
            throw new RequestFailure(403, "MEETING_CONNECTION_PARTICIPANT_REQUIRED");
        if (connection.Status != ConnectionStatus.CONNECTED) throw new RequestFailure(409, "MEETING_CONNECTED_CONNECTION_REQUIRED");
    }
    public static void RequireParticipantCompany(ParticipantIdentity identity, Connection connection)
    {
        if (identity.AccountId == Guid.Empty || identity.CompanyId == Guid.Empty ||
            identity.CompanyId != connection.CompanyAId && identity.CompanyId != connection.CompanyBId)
            throw new RequestFailure(400, "INVALID_MEETING_PARTICIPANT_COMPANY");
    }
}
public interface IMeetingParticipantVerifier
{
    Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct);
}
public sealed class DeferredMeetingParticipantVerifier : IMeetingParticipantVerifier
{
    public Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct) =>
        throw new RequestFailure(503, "MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY");
}
public interface IMeetingUnitOfWork { Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct); }
public sealed record MeetingView(Guid MeetingId, Guid ConnectionId, string Title, string? Description, string MeetingType,
    string? LocationText, string? MeetingUrl, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status,
    Guid CreatedByAccountId, DateTimeOffset CreatedAt, long Version)
{
    public string? PartnerName { get; init; }
    public bool NeedsResponse { get; init; }
    public static MeetingView From(Meeting x) => new(x.MeetingId, x.ConnectionId, x.Title, x.Description, x.MeetingType.ToString(),
        x.LocationText, x.MeetingUrl, x.StartsAt, x.EndsAt, x.Status.ToString(), x.CreatedByAccountId, x.CreatedAt, x.Version);
}
public sealed record MeetingParticipantView(Guid MeetingParticipantId, Guid MeetingId, Guid CompanyId, Guid AccountId,
    string ResponseStatus, DateTimeOffset? RespondedAt, string? AccountName = null, string? CompanyName = null);
public sealed record MeetingHistoryView(Guid MeetingHistoryId, Guid MeetingId, string EventType, string? Details,
    Guid? ChangedByAccountId, DateTimeOffset OccurredAt);
public sealed record MeetingDetailView(MeetingView Meeting, IReadOnlyList<MeetingParticipantView> Participants);
public interface IMeetingStore
{
    Task<IReadOnlyList<Guid>> TenantContextsAsync(Guid connection, CancellationToken ct) =>
        Task.FromException<IReadOnlyList<Guid>>(new RequestFailure(503, "MEETING_CONTEXT_UNAVAILABLE"));
    Task<Meeting?> ByRequestAsync(Guid account, Guid key, CancellationToken ct);
    Task<List<Meeting>> UpcomingAsync(Guid connection, DateTimeOffset now, CancellationToken ct);
    Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct);
    Task<Meeting?> GetAsync(Guid company, Guid id, CancellationToken ct);
    Task<List<MeetingParticipant>> ParticipantsAsync(Guid id, CancellationToken ct);
    void Add(Meeting meeting);
    void Add(MeetingParticipant participant);
    void Add(MeetingHistory history);
    Task<MeetingDetailView?> DetailAsync(Guid company, Guid id, CancellationToken ct);
    Task<PagedResult<MeetingView>> ListAsync(Guid company, string? status, DateTimeOffset? from, DateTimeOffset? to, int page, int size, CancellationToken ct, string? view = null, Guid? account = null);
    Task<PagedResult<MeetingHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct);
}
public static class MeetingExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (MeetingRuleViolation e) { throw new RequestFailure(e.Conflict ? 409 : 400, e.Message); }
    }
}
public sealed record MeetingChangedV1(Guid MeetingId, Guid ConnectionId, string Status, long Version, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
