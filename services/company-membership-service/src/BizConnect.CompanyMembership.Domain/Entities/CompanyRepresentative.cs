using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Representative account references are profile metadata, not IAM authority.
public sealed class CompanyRepresentative
{
    public Guid RepresentativeId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid AccountId { get; set; }
    public string FullNameSnapshot { get; set; } = string.Empty;
    public string? PositionTitle { get; set; }
    public bool IsPrimary { get; set; }
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
