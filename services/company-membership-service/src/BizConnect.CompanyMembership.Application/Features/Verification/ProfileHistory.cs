using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
/// <summary>Writes the append-only profile history (one row per changed value).</summary>
public static class ProfileHistory
{
    public static void Record(ICompanyDataStore store, Guid companyId, string field, string? oldValue, string? newValue, ProfileChangeSource source, Guid? caseId, Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue)
            return;
        store.Add(new CompanyProfileChange { ChangeId = Guid.NewGuid(), CompanyId = companyId, Field = field, OldValue = oldValue, NewValue = newValue, Source = source, CaseId = caseId, ChangedByAccountId = actorId, ChangedAt = at });
    }
}
