using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
public sealed class GetTenantApplicationQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<GetTenantApplicationQuery, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(GetTenantApplicationQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.ApplicationId;
        var ct = cancellationToken;
        return await ViewAsync(await ReviewApplicationAsync(tenantId, id, ct), ct, true);
    }
}
