using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class BusinessRegistration : IVersionedEntity
{
    public Guid RegistrationId { get; set; }
    public Guid ApplicantAccountId { get; set; }
    public Guid CompanyId { get; set; }
    public BusinessRegistrationStatus Status { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public Guid? ReviewedByAccountId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
