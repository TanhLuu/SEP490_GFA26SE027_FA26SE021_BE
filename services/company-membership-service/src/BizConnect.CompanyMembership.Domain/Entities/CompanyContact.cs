using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class CompanyContact
{
    public Guid CompanyContactId { get; set; }
    public Guid CompanyId { get; set; }
    public ContactType ContactType { get; set; }
    public string? Label { get; set; }
    public string Value { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public VisibilityLevel VisibilityLevel { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
