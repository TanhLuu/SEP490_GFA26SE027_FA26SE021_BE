namespace BizConnect.B2BNetworking.Domain;

public sealed class NetworkingRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}
public readonly record struct CompanyPair(Guid CompanyAId, Guid CompanyBId)
{
    // Ordinal UUID text order is independent of direction and culture.
    public static CompanyPair Create(Guid from, Guid to)
    {
        if (from == Guid.Empty || to == Guid.Empty || from == to) throw new NetworkingRuleViolation("INVALID_CONNECTION_PAIR");
        return string.CompareOrdinal(from.ToString("N"), to.ToString("N")) < 0 ? new(from, to) : new(to, from);
    }
    public bool Contains(Guid company) => company == CompanyAId || company == CompanyBId;
}
public static class NetworkingPolicy
{
    public static string? OptionalText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Trim().Length > 4000 || text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new NetworkingRuleViolation("INVALID_NETWORKING_TEXT");
        return text.Trim();
    }
    public static ConnectionSourceType Context(Guid tenant, string source, Guid? reference)
    {
        if (tenant == Guid.Empty || !DomainEnum.TryParse<ConnectionSourceType>(source, out var type) ||
            (type == ConnectionSourceType.DIRECT ? reference.HasValue : !reference.HasValue || reference == Guid.Empty))
            throw new NetworkingRuleViolation("INVALID_CONNECTION_CONTEXT");
        return type;
    }
}
public sealed class BusinessIntroduction
{
    private BusinessIntroduction() { }
    public Guid IntroductionId { get; private set; }
    public IntroducerType IntroducerType { get; private set; }
    public Guid? IntroducerId { get; private set; }
    public Guid FromCompanyId { get; private set; }
    public Guid ToCompanyId { get; private set; }
    public Guid? BusinessNeedId { get; private set; }
    public string? Message { get; private set; }
    public IntroductionStatus Status { get; private set; } = IntroductionStatus.SENT;
    public DateTimeOffset CreatedAt { get; private set; }
    public static BusinessIntroduction Send(string type, Guid introducer, Guid from, Guid to, Guid? need,
        string? message, DateTimeOffset now)
    {
        _ = CompanyPair.Create(from, to);
        if (!DomainEnum.TryParse<IntroducerType>(type, out var introducerType) || introducer == Guid.Empty || need == Guid.Empty)
            throw new NetworkingRuleViolation("INVALID_INTRODUCTION");
        return new()
        {
            IntroductionId = Guid.NewGuid(),
            IntroducerType = introducerType,
            IntroducerId = introducer,
            FromCompanyId = from,
            ToCompanyId = to,
            BusinessNeedId = need,
            Message = NetworkingPolicy.OptionalText(message),
            CreatedAt = now.ToUniversalTime()
        };
    }
    public void Respond(Guid company, bool accept)
    {
        if (company != ToCompanyId) throw new NetworkingRuleViolation("INTRODUCTION_RECIPIENT_REQUIRED");
        if (Status != IntroductionStatus.SENT) throw new NetworkingRuleViolation("INTRODUCTION_STATE_CONFLICT", true);
        Status = accept ? IntroductionStatus.ACCEPTED : IntroductionStatus.DECLINED;
    }
}
public sealed class Connection
{
    private Connection() { }
    public Guid ConnectionId { get; private set; }
    public Guid CompanyAId { get; private set; }
    public Guid CompanyBId { get; private set; }
    public Guid RequestedByCompanyId { get; private set; }
    public ConnectionStatus Status { get; private set; } = ConnectionStatus.PENDING;
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? ConnectedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public Guid? BlockedByCompanyId { get; private set; }
    public long Version { get; private set; }
    public CompanyPair Pair => new(CompanyAId, CompanyBId);
    public static Connection Request(Guid requester, Guid target, DateTimeOffset now)
    {
        var pair = CompanyPair.Create(requester, target);
        return new()
        {
            ConnectionId = Guid.NewGuid(),
            CompanyAId = pair.CompanyAId,
            CompanyBId = pair.CompanyBId,
            RequestedByCompanyId = requester,
            RequestedAt = now.ToUniversalTime()
        };
    }
    public void Transition(Guid company, string next, long expectedVersion, DateTimeOffset now) =>
        Transition(company, DomainEnum.TryParse<ConnectionStatus>(next, out var status) ? status
            : throw new NetworkingRuleViolation("INVALID_CONNECTION_TRANSITION"), expectedVersion, now);

    public void Transition(Guid company, ConnectionStatus next, long expectedVersion, DateTimeOffset now)
    {
        if (!Pair.Contains(company)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (expectedVersion < 0 || expectedVersion != Version) throw new NetworkingRuleViolation("CONNECTION_VERSION_CONFLICT", true);
        if (next is ConnectionStatus.CONNECTED or ConnectionStatus.DECLINED)
        {
            if (company == RequestedByCompanyId) throw new NetworkingRuleViolation("CONNECTION_RECIPIENT_REQUIRED");
            if (Status != ConnectionStatus.PENDING) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else if (next == ConnectionStatus.CANCELLED)
        {
            if (Status != ConnectionStatus.PENDING || company != RequestedByCompanyId)
                throw new NetworkingRuleViolation("CONNECTION_REQUESTER_REQUIRED");
        }
        else if (next == ConnectionStatus.CLOSED)
        {
            if (Status != ConnectionStatus.CONNECTED) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else if (next == ConnectionStatus.BLOCKED)
        {
            if (Status is not (ConnectionStatus.PENDING or ConnectionStatus.CONNECTED)) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else throw new NetworkingRuleViolation("INVALID_CONNECTION_TRANSITION");
        Status = next;
        if (next == ConnectionStatus.CONNECTED) ConnectedAt ??= now.ToUniversalTime();
        if (next is ConnectionStatus.CLOSED or ConnectionStatus.CANCELLED or ConnectionStatus.DECLINED or ConnectionStatus.BLOCKED) ClosedAt = now.ToUniversalTime();
        if (next == ConnectionStatus.BLOCKED) BlockedByCompanyId = company;
        Version = checked(Version + 1);
    }
    public void Unblock(Guid company, long expectedVersion, DateTimeOffset now)
    {
        if (!Pair.Contains(company)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (Status != ConnectionStatus.BLOCKED) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        if (BlockedByCompanyId != company) throw new NetworkingRuleViolation("CONNECTION_BLOCKER_REQUIRED");
        if (expectedVersion < 0 || expectedVersion != Version) throw new NetworkingRuleViolation("CONNECTION_VERSION_CONFLICT", true);
        Status = ConnectionStatus.CLOSED;
        BlockedByCompanyId = null;
        ClosedAt = now.ToUniversalTime();
        Version = checked(Version + 1);
    }
    public void RequestAgain(Guid requester, DateTimeOffset now, TimeSpan cooldown)
    {
        if (!Pair.Contains(requester)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (Status is not (ConnectionStatus.DECLINED or ConnectionStatus.CLOSED or ConnectionStatus.CANCELLED))
            throw new NetworkingRuleViolation("CONNECTION_REOPEN_POLICY_REQUIRED", true);
        if (ClosedAt is null || now < ClosedAt.Value + cooldown)
            throw new NetworkingRuleViolation("CONNECTION_RETRY_COOLDOWN", true);
        RequestedByCompanyId = requester;
        RequestedAt = now.ToUniversalTime();
        ClosedAt = null;
        Status = ConnectionStatus.PENDING;
        Version = checked(Version + 1);
    }
    public void RequireReusable()
    {
        if (Status is not (ConnectionStatus.PENDING or ConnectionStatus.CONNECTED)) throw new NetworkingRuleViolation("CONNECTION_REOPEN_POLICY_REQUIRED", true);
    }
}
public sealed class ConnectionContext
{
    private ConnectionContext() { }
    public Guid ConnectionContextId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public Guid? TenantId { get; private set; }
    public ConnectionSourceType SourceType { get; private set; }
    public Guid? SourceRefId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public static ConnectionContext Create(Guid connection, Guid tenant, string source, Guid? reference, DateTimeOffset now)
    {
        var type = NetworkingPolicy.Context(tenant, source, reference);
        if (connection == Guid.Empty) throw new NetworkingRuleViolation("INVALID_CONNECTION_CONTEXT");
        return new()
        {
            ConnectionContextId = Guid.NewGuid(),
            ConnectionId = connection,
            TenantId = tenant,
            SourceType = type,
            SourceRefId = reference,
            CreatedAt = now.ToUniversalTime()
        };
    }
}
public sealed class ConnectionHistory
{
    private ConnectionHistory() { }
    public Guid ConnectionHistoryId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public ConnectionStatus? FromStatus { get; private set; }
    public ConnectionStatus ToStatus { get; private set; }
    public Guid? ChangedByAccountId { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public static ConnectionHistory Create(Guid connection, ConnectionStatus? from, ConnectionStatus to, Guid account, string? reason, DateTimeOffset now)
    {
        if (connection == Guid.Empty || account == Guid.Empty || !Enum.IsDefined(to) || from is { } f && !Enum.IsDefined(f))
            throw new NetworkingRuleViolation("INVALID_CONNECTION_HISTORY");
        return new()
        {
            ConnectionHistoryId = Guid.NewGuid(),
            ConnectionId = connection,
            FromStatus = from,
            ToStatus = to,
            ChangedByAccountId = account,
            Reason = NetworkingPolicy.OptionalText(reason),
            OccurredAt = now.ToUniversalTime()
        };
    }
}
