using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
// The actor is resolved through trusted IAM responses, never request DTOs or external identity headers.
public interface IBusinessActor
{
    Guid AccountId { get; }

    Task ApplicantAsync(CancellationToken ct);
    Task SuperAdminAsync(CancellationToken ct);
    Task OwnerAsync(Guid companyId, CancellationToken ct);
    Task AssociationAsync(Guid tenantId, CancellationToken ct);
}
