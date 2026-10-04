namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipContact
{
    public Guid MembershipContactId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid? AccountId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PositionTitle { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool IsPrimary { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
