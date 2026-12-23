using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CancelRegistration;
/// <summary>Closes a registration before approval and releases its tax ID and its applicant's account. The registration,
/// its company record, documents and history stay readable but can never be edited, submitted or approved again.</summary>
public sealed class CancelRegistrationCommandHandler(RegistrationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<CancelRegistrationCommand, RegistrationView>
{
    public async Task<RegistrationView> Handle(CancelRegistrationCommand request, CancellationToken cancellationToken)
    {
        var(id, input, admin) = request;
        var ct = cancellationToken;
        // The review transitions take the same lock; the version check then lets only one of approve and cancel win.
        return await store.SerializedAsync(DocumentTypeCatalogActions.LockId, async () =>
        {
            var registration = await actions.LoadAsync(id, admin, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(BusinessRegistrationRules.Cancellable(registration.Status), 409, "INVALID_REGISTRATION_TRANSITION");
            Rules.Require(!admin || !string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
            var company = await actions.CompanyAsync(registration, ct);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "INVALID_COMPANY_STATE");
            var now = clock.GetUtcNow();
            var previous = registration.Status;
            registration.Status = BusinessRegistrationStatus.CANCELLED;
            registration.UpdatedAt = now;
            // An earlier request for more information stays in the history; it is not why the registration ended.
            registration.DecisionReason = admin ? input.Reason!.Trim() : null;
            registration.ReviewedAt = admin ? now : null;
            registration.ReviewedByAccountId = admin ? actor.AccountId : null;
            company.RegistrationCancelledAt = company.UpdatedAt = now;
            company.TaxIdReserved = false;
            store.Add(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = id, FromStatus = previous, ToStatus = BusinessRegistrationStatus.CANCELLED, Reason = registration.DecisionReason, ChangedByAccountId = actor.AccountId, ChangedAt = now });
            // Applicants who cancel their own registration already know.
            if (admin)
                store.Add(MembershipNotifications.Registration(registration, now));
            await store.SaveAsync(ct);
            return await actions.ViewAsync(registration, company, ct);
        }, ct);
    }
}
