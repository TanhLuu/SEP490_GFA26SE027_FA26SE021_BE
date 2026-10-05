using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipApplication : IVersionedEntity
{
    public Guid ApplicationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? InvitationId { get; set; }
    public Guid? RequestedTierId { get; set; }
    public Guid? ApprovedTierId { get; set; }
    public MembershipApplicationStatus Status { get; set; }
    public Guid SubmittedByAccountId { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public Guid? ReviewedByAccountId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
