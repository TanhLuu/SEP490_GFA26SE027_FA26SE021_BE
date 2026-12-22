using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public interface IRegistrationStore
{
    /// <summary>Whether another company already holds this (normalized) tax id; drafts and cancelled registrations hold none. Tax ids are encrypted: never compare them in a query.</summary>
    Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct);
    /// <summary>Registrations waiting for the platform come first, the longest wait on top; <paramref name="submittedBefore"/> keeps only those last submitted before it.</summary>
    Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct, DateTimeOffset? submittedBefore = null);
    Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct);
}
