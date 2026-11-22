using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed class MemberProfileActions(ICompanyDataStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly ICompanyOwnerLookup owners = owners;
    private readonly IDocumentStorage storage = storage;
    public async Task<Membership> MemberAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
}
