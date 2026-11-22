using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;

/// <summary>API shape of <see cref="BusinessRegistrationHistory"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record BusinessRegistrationHistoryView(Guid HistoryId, Guid RegistrationId, BusinessRegistrationStatus? FromStatus, BusinessRegistrationStatus ToStatus, string? Reason, Guid? ChangedByAccountId, DateTimeOffset ChangedAt)
{
    public static BusinessRegistrationHistoryView From(BusinessRegistrationHistory x) => new(x.HistoryId, x.RegistrationId, x.FromStatus, x.ToStatus, x.Reason, x.ChangedByAccountId, x.ChangedAt);
}
