using MediatR;

using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Features.AiContext;
public interface IAiMembershipSnapshotSource
{
    Task<IReadOnlyList<AiMembershipSnapshot>> PageAsync(Guid tenantId, int page, int size, Func<BizConnect.CompanyMembership.Domain.Entities.Membership, BizConnect.CompanyMembership.Domain.Entities.Company, bool> isEligible, Func<Guid, BizConnect.CompanyMembership.Domain.Entities.Company, BizConnect.CompanyMembership.Domain.Entities.Membership, bool, IReadOnlyList<string>, AiMembershipSnapshot> project, CancellationToken ct);
}
