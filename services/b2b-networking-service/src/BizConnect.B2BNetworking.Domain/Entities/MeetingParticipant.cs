using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class MeetingParticipant
{
    public Guid MeetingParticipantId { get; set; }
    public Guid MeetingId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid AccountId { get; set; }
    public MeetingResponseStatus ResponseStatus { get; set; } = MeetingResponseStatus.PENDING;
    public DateTimeOffset? RespondedAt { get; set; }
}
