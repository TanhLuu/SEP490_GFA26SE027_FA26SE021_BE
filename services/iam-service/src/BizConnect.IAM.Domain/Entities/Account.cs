using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Global IAM identity. Tenant/company membership is represented by external scoped assignments, never embedded ownership entities.</summary>
public sealed class Account
{
    public Guid AccountId { get; set; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public string? Phone { get; set; }
    public AccountStatus Status { get; set; }
    public DateTimeOffset? EmailVerifiedAt { get; set; }
    public AccountCreationSource CreationSource { get; set; }
    public Guid? CreatedByAccountId { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    /// <summary>Reason an administrator gave for the current status, and who gave it; null for self-service changes.</summary>
    public string? StatusReason { get; set; }
    public Guid? StatusChangedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; } = 0L;
}
