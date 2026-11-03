using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class CompanyVerificationHistory
{
    public Guid HistoryId { get; set; }
    public Guid CaseId { get; set; }
    public VerificationCaseStatus? FromStatus { get; set; }
    public VerificationCaseStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
