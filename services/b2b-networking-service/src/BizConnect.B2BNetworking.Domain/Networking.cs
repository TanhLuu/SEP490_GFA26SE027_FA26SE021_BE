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
    public static readonly IReadOnlySet<string> IntroducerTypes = new HashSet<string> { "BUSINESS" };
    public static readonly IReadOnlySet<string> IntroductionStatuses = new HashSet<string> { "PROPOSED", "SENT", "ACCEPTED", "DECLINED", "EXPIRED" };
    public static readonly IReadOnlySet<string> ConnectionStatuses = new HashSet<string> { "PENDING", "CONNECTED", "DECLINED", "BLOCKED", "CLOSED", "CANCELLED" };
    public static readonly IReadOnlySet<string> SourceTypes = new HashSet<string> { "BUSINESS_NEED", "INTRODUCTION", "EVENT", "DIRECT" };
    public static string? OptionalText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Trim().Length > 4000 || text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new NetworkingRuleViolation("INVALID_NETWORKING_TEXT");
        return text.Trim();
    }
    public static void Context(Guid tenant, string source, Guid? reference)
    {
        if (tenant == Guid.Empty || !SourceTypes.Contains(source) ||
            (source == "DIRECT" ? reference.HasValue : !reference.HasValue || reference == Guid.Empty))
            throw new NetworkingRuleViolation("INVALID_CONNECTION_CONTEXT");
    }
}
public sealed class BusinessIntroduction
{
    private BusinessIntroduction() { }
    public Guid IntroductionId { get; private set; }
    public string IntroducerType { get; private set; } = "";
    public Guid? IntroducerId { get; private set; }
    public Guid FromCompanyId { get; private set; }
    public Guid ToCompanyId { get; private set; }
    public Guid? BusinessNeedId { get; private set; }
    public string? Message { get; private set; }
    public string Status { get; private set; } = "SENT";
    public DateTimeOffset CreatedAt { get; private set; }
    public static BusinessIntroduction Send(string type, Guid introducer, Guid from, Guid to, Guid? need,
        string? message, DateTimeOffset now)
    {
        _ = CompanyPair.Create(from, to);
        if (type != "BUSINESS" || introducer == Guid.Empty || need == Guid.Empty)
            throw new NetworkingRuleViolation("INVALID_INTRODUCTION");
        return new()
        {
            IntroductionId = Guid.NewGuid(),
            IntroducerType = type,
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
        if (Status != "SENT") throw new NetworkingRuleViolation("INTRODUCTION_STATE_CONFLICT", true);
        Status = accept ? "ACCEPTED" : "DECLINED";
    }
}
public sealed class Connection
{
    private Connection() { }
    public Guid ConnectionId { get; private set; }
    public Guid CompanyAId { get; private set; }
    public Guid CompanyBId { get; private set; }
    public Guid RequestedByCompanyId { get; private set; }
    public string Status { get; private set; } = "PENDING";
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
    public void Transition(Guid company, string next, long expectedVersion, DateTimeOffset now)
    {
        if (!Pair.Contains(company)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (expectedVersion < 0 || expectedVersion != Version) throw new NetworkingRuleViolation("CONNECTION_VERSION_CONFLICT", true);
        if (next is "CONNECTED" or "DECLINED")
        {
            if (company == RequestedByCompanyId) throw new NetworkingRuleViolation("CONNECTION_RECIPIENT_REQUIRED");
            if (Status != "PENDING") throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else if (next == "CANCELLED")
        {
            if (Status != "PENDING" || company != RequestedByCompanyId)
                throw new NetworkingRuleViolation("CONNECTION_REQUESTER_REQUIRED");
        }
        else if (next == "CLOSED")
        {
            if (Status != "CONNECTED") throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else if (next == "BLOCKED")
        {
            if (Status is not ("PENDING" or "CONNECTED")) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else throw new NetworkingRuleViolation("INVALID_CONNECTION_TRANSITION");
        Status = next;
        if (next == "CONNECTED") ConnectedAt ??= now.ToUniversalTime();
        if (next is "CLOSED" or "CANCELLED" or "DECLINED" or "BLOCKED") ClosedAt = now.ToUniversalTime();
        if (next == "BLOCKED") BlockedByCompanyId = company;
        Version = checked(Version + 1);
    }
    public void Unblock(Guid company, long expectedVersion, DateTimeOffset now)
    {
        if (!Pair.Contains(company)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (Status != "BLOCKED") throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        if (BlockedByCompanyId != company) throw new NetworkingRuleViolation("CONNECTION_BLOCKER_REQUIRED");
        if (expectedVersion < 0 || expectedVersion != Version) throw new NetworkingRuleViolation("CONNECTION_VERSION_CONFLICT", true);
        Status = "CLOSED";
        BlockedByCompanyId = null;
        ClosedAt = now.ToUniversalTime();
        Version = checked(Version + 1);
    }
    public void RequestAgain(Guid requester, DateTimeOffset now, TimeSpan cooldown)
    {
        if (!Pair.Contains(requester)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (Status is not ("DECLINED" or "CLOSED" or "CANCELLED"))
            throw new NetworkingRuleViolation("CONNECTION_REOPEN_POLICY_REQUIRED", true);
        if (ClosedAt is null || now < ClosedAt.Value + cooldown)
            throw new NetworkingRuleViolation("CONNECTION_RETRY_COOLDOWN", true);
        RequestedByCompanyId = requester;
        RequestedAt = now.ToUniversalTime();
        ClosedAt = null;
        Status = "PENDING";
        Version = checked(Version + 1);
    }
    public void RequireReusable()
    {
        if (Status is not ("PENDING" or "CONNECTED")) throw new NetworkingRuleViolation("CONNECTION_REOPEN_POLICY_REQUIRED", true);
    }
}
public sealed class ConnectionContext
{
    private ConnectionContext() { }
    public Guid ConnectionContextId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public Guid? TenantId { get; private set; }
    public string SourceType { get; private set; } = "";
    public Guid? SourceRefId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public static ConnectionContext Create(Guid connection, Guid tenant, string source, Guid? reference, DateTimeOffset now)
    {
        NetworkingPolicy.Context(tenant, source, reference);
        if (connection == Guid.Empty) throw new NetworkingRuleViolation("INVALID_CONNECTION_CONTEXT");
        return new()
        {
            ConnectionContextId = Guid.NewGuid(),
            ConnectionId = connection,
            TenantId = tenant,
            SourceType = source,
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
    public string? FromStatus { get; private set; }
    public string ToStatus { get; private set; } = "";
    public Guid? ChangedByAccountId { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public static ConnectionHistory Create(Guid connection, string? from, string to, Guid account, string? reason, DateTimeOffset now)
    {
        if (connection == Guid.Empty || account == Guid.Empty || !NetworkingPolicy.ConnectionStatuses.Contains(to) ||
            from is not null && !NetworkingPolicy.ConnectionStatuses.Contains(from)) throw new NetworkingRuleViolation("INVALID_CONNECTION_HISTORY");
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
