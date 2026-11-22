using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.WithdrawApplication;
/// <summary>
/// A draft or a request still waiting for the association becomes WITHDRAWN: it leaves the association's review queue
/// and the company may ask to join again. A decided request stays as it is; a member leaves the association instead.
/// </summary>
public sealed class WithdrawApplicationCommandHandler(MembershipApplicationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<WithdrawApplicationCommand, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(WithdrawApplicationCommand request, CancellationToken cancellationToken)
    {
        var id = request.ApplicationId;
        var input = request.Input;
        var ct = cancellationToken;
        await actor.ApplicantAsync(ct);
        var candidate = (await store.ListAsync<MembershipApplication>(x => x.ApplicationId == id, ct)).SingleOrDefault() ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
        await actor.OwnerAsync(candidate.CompanyId, ct);
        return await store.SerializedAsync(candidate.TenantId, async () =>
        {
            var application = await actions.OwnerApplicationAsync(id, ct);
            Rules.Version(application.Version, input.Version);
            Rules.Require(MembershipApplicationRules.Transition(application.Status, MembershipApplicationStatus.WITHDRAWN), 409, "INVALID_APPLICATION_TRANSITION");
            application.Status = MembershipApplicationStatus.WITHDRAWN;
            application.ReviewedAt = clock.GetUtcNow();
            await actions.SaveAsync(application, ct);
            return await actions.ViewAsync(application, ct);
        }, ct);
    }
}
