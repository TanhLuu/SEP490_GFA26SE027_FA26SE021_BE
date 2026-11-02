using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
public sealed class CreateApplicationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<CreateApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(CreateApplicationCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var input = request.Input;
        var ct = cancellationToken;
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var company = await OwnerCompanyAsync(companyId, ct);
            return await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateDraftInTransaction.ApplicationCreateDraftInTransactionCommand(company, input.TenantId, null), ct);
        }, ct);
    }
}
