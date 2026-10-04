using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipInformationRequest
{
    public Guid InformationRequestId { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public string Message { get; set; } = string.Empty;
    public InformationRequestStatus Status { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
    public string? ResponseMessage { get; set; }
}
