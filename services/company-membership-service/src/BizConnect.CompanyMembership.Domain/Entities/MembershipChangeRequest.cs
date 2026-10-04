using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipChangeRequest
{
    public Guid ChangeRequestId { get; set; }
    public Guid MembershipId { get; set; }
    public MembershipChangeRequestType RequestType { get; set; }
    public Guid? RequestedTierId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public string? Reason { get; set; }
    public MembershipChangeRequestStatus Status { get; set; }
    public Guid? ReviewedByAccountId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
