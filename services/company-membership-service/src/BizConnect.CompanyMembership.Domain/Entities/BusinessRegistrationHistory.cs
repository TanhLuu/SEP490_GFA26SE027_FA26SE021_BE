using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class BusinessRegistrationHistory
{
    public Guid HistoryId { get; set; }
    public Guid RegistrationId { get; set; }
    public BusinessRegistrationStatus? FromStatus { get; set; }
    public BusinessRegistrationStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
