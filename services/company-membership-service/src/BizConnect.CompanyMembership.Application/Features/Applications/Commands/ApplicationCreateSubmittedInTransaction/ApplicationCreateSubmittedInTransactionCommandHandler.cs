using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateSubmittedInTransaction;
public sealed class ApplicationCreateSubmittedInTransactionCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<ApplicationCreateSubmittedInTransactionCommand, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(ApplicationCreateSubmittedInTransactionCommand request, CancellationToken ct)
    {
        var company = request.company;
        var tenantId = request.tenantId;
        var invitationId = request.invitationId;
        var view = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateDraftInTransaction.ApplicationCreateDraftInTransactionCommand(company, tenantId, invitationId), ct);
        view.Application.Status = MembershipApplicationStatus.SUBMITTED;
        view.Application.SubmittedAt = clock.GetUtcNow();
        await SaveAsync(view.Application, ct);
        return view;
    }
}
