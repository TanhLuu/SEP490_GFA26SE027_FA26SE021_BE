using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public interface IRegistrationStore
{
    /// <summary>Whether another company already has this (normalized) tax id. Tax ids are encrypted: never compare them in a query.</summary>
    Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct);
    Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct);
}
