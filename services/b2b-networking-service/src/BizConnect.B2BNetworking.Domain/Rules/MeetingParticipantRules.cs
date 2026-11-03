using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MeetingParticipantRules
{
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
    public static void Respond(this MeetingParticipant meetingParticipant, Guid account, bool accept, DateTimeOffset now)
    {
        if (account != meetingParticipant.AccountId) throw new MeetingRuleViolation("MEETING_OWN_RESPONSE_REQUIRED");
        if (meetingParticipant.ResponseStatus != MeetingResponseStatus.PENDING) throw new MeetingRuleViolation("MEETING_RESPONSE_CONFLICT", true);
        meetingParticipant.ResponseStatus = accept ? MeetingResponseStatus.ACCEPTED : MeetingResponseStatus.DECLINED; meetingParticipant.RespondedAt = now.ToUniversalTime();
    }
    public static void Reset(this MeetingParticipant meetingParticipant) { meetingParticipant.ResponseStatus = MeetingResponseStatus.PENDING; meetingParticipant.RespondedAt = null; }
}
