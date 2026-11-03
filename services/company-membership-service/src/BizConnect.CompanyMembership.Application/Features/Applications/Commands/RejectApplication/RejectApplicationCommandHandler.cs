using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
public sealed class RejectApplicationCommandHandler(MembershipApplicationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<RejectApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(RejectApplicationCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.ApplicationId;
        var input = request.Input;
        var ct = cancellationToken;
        return store.TransactionAsync(async () =>
        {
            var application = await actions.ReviewApplicationAsync(tenantId, id, ct);
            Rules.Version(application.Version, input.Version);
            Rules.Require(MembershipApplicationRules.Transition(application.Status, MembershipApplicationStatus.REJECTED), 409, "INVALID_APPLICATION_TRANSITION");
            Rules.Require(!string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
            application.Status = MembershipApplicationStatus.REJECTED;
            application.DecisionReason = input.Reason;
            application.ReviewedByAccountId = actor.AccountId;
            application.ReviewedAt = clock.GetUtcNow();
            // Committed with the decision; the Business Owner is notified after commit by the outbox dispatcher.
            store.Add(MembershipNotifications.JoinRejected(application, application.ReviewedAt.Value));
            await actions.SaveAsync(application, ct);
            return await actions.ViewAsync(application, ct);
        }, ct);
    }
}
