using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
// The actor is resolved through trusted IAM responses, never request DTOs or external identity headers.
public interface IBusinessActor
{
    Guid AccountId { get; }

    Task ApplicantAsync(CancellationToken ct);
    /// <summary>True when IAM already makes the caller owner of a company (one active authority per account).</summary>
    Task<bool> OwnsCompanyAsync(CancellationToken ct);
    Task SuperAdminAsync(CancellationToken ct);
    Task OwnerAsync(Guid companyId, CancellationToken ct);
    Task AssociationAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Association Admin, or association staff whose role may read a list that names companies (fee invoices, support requests).</summary>
    Task CompanyNameReaderAsync(Guid tenantId, CancellationToken ct);
}
