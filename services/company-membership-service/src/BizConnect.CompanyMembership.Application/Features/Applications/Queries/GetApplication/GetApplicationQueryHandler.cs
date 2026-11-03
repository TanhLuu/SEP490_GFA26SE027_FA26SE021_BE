using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
public sealed class GetApplicationQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<GetApplicationQuery, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(GetApplicationQuery request, CancellationToken cancellationToken)
    {
        var id = request.ApplicationId;
        var ct = cancellationToken;
        return await ViewAsync(await OwnerApplicationAsync(id, ct), ct);
    }
}
