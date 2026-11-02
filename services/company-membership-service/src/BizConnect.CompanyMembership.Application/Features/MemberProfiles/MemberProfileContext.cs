using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public abstract class MemberProfileContext(ICompanyDataStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly ICompanyOwnerLookup owners = owners;
    protected readonly IDocumentStorage storage = storage;
    protected readonly MediatR.ISender mediator = mediator;
    protected async Task<Membership> MemberAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
}
