using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
public sealed class RejectApplicationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<RejectApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(RejectApplicationCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.ApplicationId;
        var input = request.Input;
        var ct = cancellationToken;
        return store.TransactionAsync(async () =>
        {
            var application = await ReviewApplicationAsync(tenantId, id, ct);
            Rules.Version(application.Version, input.Version);
            Rules.Require(MembershipRules.Transition(application.Status, MembershipApplicationStatus.REJECTED), 409, "INVALID_APPLICATION_TRANSITION");
            Rules.Require(!string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
            application.Status = MembershipApplicationStatus.REJECTED;
            application.DecisionReason = input.Reason;
            application.ReviewedByAccountId = actor.AccountId;
            application.ReviewedAt = clock.GetUtcNow();
            // Committed with the decision; the Business Owner is notified after commit by the outbox dispatcher.
            store.Add(MembershipNotifications.JoinRejected(application, application.ReviewedAt.Value));
            await SaveAsync(application, ct);
            return await ViewAsync(application, ct);
        }, ct);
    }
}
