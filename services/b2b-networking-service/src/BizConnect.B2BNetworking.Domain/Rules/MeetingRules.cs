using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MeetingRules
{
    public static Meeting Create(Guid connection, Guid creator, string title, string? description, string type,
        string? location, string? url, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (connection == Guid.Empty || creator == Guid.Empty) throw new MeetingRuleViolation("INVALID_MEETING_IDENTITY");
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 250 || description?.Length > 10000)
            throw new MeetingRuleViolation("INVALID_MEETING_TEXT");
        var meetingType = MeetingScheduleRules.Schedule(type, location, url, start, end, now);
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
    public static void RequireActive(this Meeting meeting)
    {
        if (meeting.Status is not (MeetingStatus.PROPOSED or MeetingStatus.CONFIRMED)) throw new MeetingRuleViolation("MEETING_TERMINAL", true);
    }
    public static void ExpireProposal(this Meeting meeting, DateTimeOffset now)
    {
        if (meeting.Status != MeetingStatus.PROPOSED || meeting.StartsAt > now) throw new MeetingRuleViolation("MEETING_NOT_EXPIRED", true);
        meeting.Status = MeetingStatus.CANCELLED; meeting.Version++;
    }
    public static void RequireVersion(this Meeting meeting, long expected)
    {
        if (expected < 0 || meeting.Version != expected) throw new MeetingRuleViolation("MEETING_VERSION_CONFLICT", true);
    }
    public static bool ConfirmIfReady(this Meeting meeting, IReadOnlyList<MeetingParticipant> participants, CompanyPair pair)
    {
        meeting.RequireActive();
        if (meeting.Status != MeetingStatus.PROPOSED || !participants.Any(x => x.CompanyId == pair.CompanyAId && x.ResponseStatus == MeetingResponseStatus.ACCEPTED) ||
            !participants.Any(x => x.CompanyId == pair.CompanyBId && x.ResponseStatus == MeetingResponseStatus.ACCEPTED)) return false;
        meeting.Status = MeetingStatus.CONFIRMED; meeting.Version++; return true;
    }
    public static void Reschedule(this Meeting meeting, Guid account, long expected, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now,
        IReadOnlyList<MeetingParticipant> participants)
    {
        meeting.RequireVersion(expected); meeting.RequireActive();
        if (now >= meeting.StartsAt) throw new MeetingRuleViolation("MEETING_ALREADY_STARTED", true);
        if (start == meeting.StartsAt && end == meeting.EndsAt) throw new MeetingRuleViolation("MEETING_TIME_UNCHANGED", true);
        var proposer = participants.SingleOrDefault(x => x.MeetingId == meeting.MeetingId && x.AccountId == account)
            ?? throw new MeetingRuleViolation("MEETING_OWN_PARTICIPANT_REQUIRED");
        MeetingScheduleRules.Schedule(meeting.MeetingType, meeting.LocationText, meeting.MeetingUrl, start, end, now);
        meeting.StartsAt = start.ToUniversalTime(); meeting.EndsAt = end.ToUniversalTime(); meeting.Status = MeetingStatus.PROPOSED; meeting.Version++;
        // Consent belongs to this time proposal, not permanently to the original creator.
        foreach (var participant in participants) participant.Reset();
        proposer.Respond(account, true, now);
    }
    public static void Cancel(this Meeting meeting, long expected) { meeting.RequireVersion(expected); meeting.RequireActive(); meeting.Status = MeetingStatus.CANCELLED; meeting.Version++; }
    public static void Complete(this Meeting meeting, long expected, DateTimeOffset now)
    {
        meeting.RequireVersion(expected); meeting.RequireActive();
        if (meeting.Status != MeetingStatus.CONFIRMED || now < meeting.EndsAt) throw new MeetingRuleViolation("MEETING_COMPLETION_NOT_ALLOWED", true);
        meeting.Status = MeetingStatus.COMPLETED; meeting.Version++;
    }
}
