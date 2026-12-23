using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
public sealed class CreateApplicationCommandHandler(MembershipApplicationActions actions, ICompanyDataStore store) : IRequestHandler<CreateApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(CreateApplicationCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var input = request.Input;
        var ct = cancellationToken;
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var company = await actions.OwnerCompanyAsync(companyId, ct);
            var invitationId = await actions.AcceptOpenInvitationAsync(companyId, input.TenantId, ct);
            return await actions.ApplicationCreateSubmittedInTransactionAsync(company, input.TenantId, invitationId, ct);
        }, ct);
    }
}
