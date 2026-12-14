using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;
public sealed class ApplicationRelationshipsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<ApplicationRelationshipsQuery, IReadOnlyList<AssociationRelationship>>
{
    public async Task<IReadOnlyList<AssociationRelationship>> Handle(ApplicationRelationshipsQuery request, CancellationToken ct)
    {
        var companyId = request.companyId;
        await actor.OwnerAsync(companyId, ct);
        var members = await store.ListAsync<Membership>(x => x.CompanyId == companyId && x.Status != MembershipStatus.CANCELLED, ct);
        var now = clock.GetUtcNow();
        // Waiting requests only: one past its review deadline lets the company apply again.
        var applications = (await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId && x.Status == MembershipApplicationStatus.SUBMITTED, ct)).Where(x => MembershipApplicationRules.Settle(x, now).Status == MembershipApplicationStatus.SUBMITTED).ToArray();
        return members.Select(x => new AssociationRelationship(x.TenantId, x.MembershipId, x.Status.ToString(), null, null)).Concat(applications.Where(x => !members.Any(m => m.TenantId == x.TenantId)).GroupBy(x => x.TenantId).Select(g => g.OrderByDescending(x => x.CreatedAt).First()).Select(x => new AssociationRelationship(x.TenantId, null, null, x.ApplicationId, x.Status.ToString()))).ToArray();
    }
}
