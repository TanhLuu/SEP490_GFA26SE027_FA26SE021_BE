namespace BizConnect.B2BNetworking.Domain;

public sealed class MeetingRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}
public static class MeetingRules
{
    public static MeetingType Schedule(string type, string? location, string? url, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (start <= now || start >= end) throw new MeetingRuleViolation("INVALID_MEETING_SCHEDULE");
        if (!DomainEnum.TryParse<MeetingType>(type, out var meetingType)) throw new MeetingRuleViolation("INVALID_MEETING_TYPE");
        Schedule(meetingType, location, url, start, end, now);
        return meetingType;
    }

    public static void Schedule(MeetingType type, string? location, string? url, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (start <= now || start >= end) throw new MeetingRuleViolation("INVALID_MEETING_SCHEDULE");
        if (location?.Length > 2000) throw new MeetingRuleViolation("MEETING_LOCATION_TOO_LONG");
        if (type == MeetingType.ONLINE && (string.IsNullOrWhiteSpace(url) || url.Length > 1000 ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new MeetingRuleViolation("INVALID_MEETING_URL");
        if (type == MeetingType.OFFLINE && (string.IsNullOrWhiteSpace(location) || url is not null))
            throw new MeetingRuleViolation("INVALID_OFFLINE_MEETING_LOCATION");
    }
}
public sealed class Meeting
{
    private Meeting() { }
    public Guid MeetingId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public string Title { get; private set; } = "";
    public string? Description { get; private set; }
    public MeetingType MeetingType { get; private set; }
    public string? LocationText { get; private set; }
    public string? MeetingUrl { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public MeetingStatus Status { get; private set; } = MeetingStatus.PROPOSED;
    public Guid CreatedByAccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public long Version { get; private set; }
    public static Meeting Create(Guid connection, Guid creator, string title, string? description, string type,
        string? location, string? url, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (connection == Guid.Empty || creator == Guid.Empty) throw new MeetingRuleViolation("INVALID_MEETING_IDENTITY");
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 250 || description?.Length > 10000)
            throw new MeetingRuleViolation("INVALID_MEETING_TEXT");
        var meetingType = MeetingRules.Schedule(type, location, url, start, end, now);
        return new()
        {
            MeetingId = Guid.NewGuid(),
            ConnectionId = connection,
            CreatedByAccountId = creator,
            Title = title.Trim(),
            Description = description,
            MeetingType = meetingType,
            LocationText = location,
            MeetingUrl = url,
            StartsAt = start.ToUniversalTime(),
            EndsAt = end.ToUniversalTime(),
            CreatedAt = now.ToUniversalTime()
        };
    }
    public void RequireActive()
    {
        if (Status is not (MeetingStatus.PROPOSED or MeetingStatus.CONFIRMED)) throw new MeetingRuleViolation("MEETING_TERMINAL", true);
    }
    public void ExpireProposal(DateTimeOffset now)
    {
        if (Status != MeetingStatus.PROPOSED || StartsAt > now) throw new MeetingRuleViolation("MEETING_NOT_EXPIRED", true);
        Status = MeetingStatus.CANCELLED; Version++;
    }
    public void RequireVersion(long expected)
    {
        if (expected < 0 || Version != expected) throw new MeetingRuleViolation("MEETING_VERSION_CONFLICT", true);
    }
    public bool ConfirmIfReady(IReadOnlyList<MeetingParticipant> participants, CompanyPair pair)
    {
        RequireActive();
        if (Status != MeetingStatus.PROPOSED || !participants.Any(x => x.CompanyId == pair.CompanyAId && x.ResponseStatus == MeetingResponseStatus.ACCEPTED) ||
            !participants.Any(x => x.CompanyId == pair.CompanyBId && x.ResponseStatus == MeetingResponseStatus.ACCEPTED)) return false;
        Status = MeetingStatus.CONFIRMED; Version++; return true;
    }
    public void Reschedule(Guid account, long expected, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now,
        IReadOnlyList<MeetingParticipant> participants)
    {
        RequireVersion(expected); RequireActive();
        var proposer = participants.SingleOrDefault(x => x.MeetingId == MeetingId && x.AccountId == account)
            ?? throw new MeetingRuleViolation("MEETING_OWN_PARTICIPANT_REQUIRED");
        MeetingRules.Schedule(MeetingType, LocationText, MeetingUrl, start, end, now);
        StartsAt = start.ToUniversalTime(); EndsAt = end.ToUniversalTime(); Status = MeetingStatus.PROPOSED; Version++;
        // Consent belongs to this time proposal, not permanently to the original creator.
        foreach (var participant in participants) participant.Reset();
        proposer.Respond(account, true, now);
    }
    public void Cancel(long expected) { RequireVersion(expected); RequireActive(); Status = MeetingStatus.CANCELLED; Version++; }
    public void Complete(long expected, DateTimeOffset now)
    {
        RequireVersion(expected); RequireActive();
        if (Status != MeetingStatus.CONFIRMED || now < StartsAt) throw new MeetingRuleViolation("MEETING_COMPLETION_NOT_ALLOWED", true);
        Status = MeetingStatus.COMPLETED; Version++;
    }
}
public sealed class MeetingParticipant
{
    private MeetingParticipant() { }
    public Guid MeetingParticipantId { get; private set; }
    public Guid MeetingId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid AccountId { get; private set; }
    public MeetingResponseStatus ResponseStatus { get; private set; } = MeetingResponseStatus.PENDING;
    public DateTimeOffset? RespondedAt { get; private set; }
    public static MeetingParticipant Invite(Guid meeting, Guid company, Guid account, DateTimeOffset? creatorResponse = null)
    {
        if (meeting == Guid.Empty || company == Guid.Empty || account == Guid.Empty) throw new MeetingRuleViolation("INVALID_MEETING_PARTICIPANT");
        return new()
        {
            MeetingParticipantId = Guid.NewGuid(),
            MeetingId = meeting,
            CompanyId = company,
            AccountId = account,
            ResponseStatus = creatorResponse is null ? MeetingResponseStatus.PENDING : MeetingResponseStatus.ACCEPTED,
            RespondedAt = creatorResponse?.ToUniversalTime()
        };
    }
    public void Respond(Guid account, bool accept, DateTimeOffset now)
    {
        if (account != AccountId) throw new MeetingRuleViolation("MEETING_OWN_RESPONSE_REQUIRED");
        if (ResponseStatus != MeetingResponseStatus.PENDING) throw new MeetingRuleViolation("MEETING_RESPONSE_CONFLICT", true);
        ResponseStatus = accept ? MeetingResponseStatus.ACCEPTED : MeetingResponseStatus.DECLINED; RespondedAt = now.ToUniversalTime();
    }
    public void Reset() { ResponseStatus = MeetingResponseStatus.PENDING; RespondedAt = null; }
}
public sealed class MeetingHistory
{
    private MeetingHistory() { }
    public Guid MeetingHistoryId { get; private set; }
    public Guid MeetingId { get; private set; }
    public string EventType { get; private set; } = "";
    public string? Details { get; private set; }
    public Guid? ChangedByAccountId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public static MeetingHistory Record(Guid meeting, string type, string? details, Guid? account, DateTimeOffset now)
    {
        if (meeting == Guid.Empty || type is not ("CREATED" or "RESCHEDULED" or "CONFIRMED" or "CANCELLED" or "COMPLETED" or "DECLINED" or "EXPIRED") || details?.Length > 1000)
            throw new MeetingRuleViolation("INVALID_MEETING_HISTORY");
        return new()
        {
            MeetingHistoryId = Guid.NewGuid(),
            MeetingId = meeting,
            EventType = type,
            Details = details,
            ChangedByAccountId = account,
            OccurredAt = now.ToUniversalTime()
        };
    }
}

