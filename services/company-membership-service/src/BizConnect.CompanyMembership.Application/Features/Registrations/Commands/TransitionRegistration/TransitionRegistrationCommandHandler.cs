using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using System.Text.Json;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;
public sealed class TransitionRegistrationCommandHandler(RegistrationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore) : IRequestHandler<TransitionRegistrationCommand, RegistrationView>
{
    public async Task<RegistrationView> Handle(TransitionRegistrationCommand request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var target = request.Target;
        var input = request.Input;
        var admin = request.Admin;
        var resubmit = request.Resubmit;
        var ct = cancellationToken;
        return await store.SerializedAsync(DocumentTypeCatalogActions.LockId, async () =>
        {
            var registration = await actions.LoadAsync(id, admin, ct);
            Rules.Version(registration.Version, input.Version);
            // Separate routes cannot become an arbitrary workflow command.
            Rules.Require(admin ? target is BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.APPROVED : target == BusinessRegistrationStatus.SUBMITTED && (resubmit ? registration.Status == BusinessRegistrationStatus.NEED_MORE_INFO : registration.Status == BusinessRegistrationStatus.DRAFT), 409, "INVALID_REGISTRATION_TRANSITION");
            Rules.Require(BusinessRegistrationRules.Transition(registration.Status, target), 409, "INVALID_REGISTRATION_TRANSITION");
            if (target == BusinessRegistrationStatus.NEED_MORE_INFO)
                Rules.Require(!string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
            var company = await actions.CompanyAsync(registration, ct);
            if (resubmit)
            {
                var history = await store.ListAsync<BusinessRegistrationHistory>(x => x.RegistrationId == id, ct);
                var returnedAt = history.Where(x => x.ToStatus == BusinessRegistrationStatus.NEED_MORE_INFO).Select(x => (DateTimeOffset? )x.ChangedAt).Max();
                var documents = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.RemovedAt == null, ct);
                Rules.Require(returnedAt is { } returned && (company.UpdatedAt > returned || registration.UpdatedAt > returned || documents.Any(x => x.UploadedAt > returned)), 400, "REGISTRATION_SUPPLEMENT_REQUIRED");
            }

            if (target is BusinessRegistrationStatus.SUBMITTED or BusinessRegistrationStatus.APPROVED)
            {
                Rules.Require(await queries.CountAsync<BusinessRegistration>(x => x.ApplicantAccountId == registration.ApplicantAccountId && x.RegistrationId != registration.RegistrationId && x.Status != BusinessRegistrationStatus.CANCELLED, ct) == 0, 409, "REGISTRATION_ACCOUNT_CONFLICT");
                CompanyProfileRules.Validate(company, clock);
                if (target == BusinessRegistrationStatus.SUBMITTED)
                {
                    // The tax ID belongs to the first registration submitted with it; the unique index decides a tie.
                    Rules.Require(!await registrationStore.TaxIdInUseAsync(company.TaxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
                    company.TaxIdReserved = true;
                }

                await DocumentEvidence.RegistrationAsync(store, storage, id, ct);
            }

            var now = clock.GetUtcNow();
            var previous = registration.Status;
            var decisionReason = target == BusinessRegistrationStatus.NEED_MORE_INFO ? input.Reason?.Trim() : null;
            registration.Status = target;
            registration.UpdatedAt = now;
            if (target == BusinessRegistrationStatus.SUBMITTED)
                registration.SubmittedAt ??= now;
            if (resubmit)
            {
                // The old decision remains immutable in history; the new review has no decision yet.
                registration.DecisionReason = null;
                registration.ReviewedAt = null;
                registration.ReviewedByAccountId = null;
            }

            if (admin)
                registration.ReviewedByAccountId = actor.AccountId;
            if (target is BusinessRegistrationStatus.APPROVED or BusinessRegistrationStatus.NEED_MORE_INFO)
            {
                registration.ReviewedAt = now;
                registration.DecisionReason = decisionReason;
            }

            store.Add(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = id, FromStatus = previous, ToStatus = target, Reason = admin ? decisionReason : null, ChangedByAccountId = actor.AccountId, ChangedAt = now });
            if (target == BusinessRegistrationStatus.APPROVED)
            {
                Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "INVALID_COMPANY_STATE");
                company.Status = CompanyStatus.ACTIVE;
                company.VerifiedAt = company.UpdatedAt = now;
                // Commit approval and its authoritative owner evidence together. Delivery runs after commit.
                store.Add(new OutboxMessage { EventId = Guid.NewGuid(), EventType = "BusinessRegistrationApproved", AggregateType = "BusinessRegistration", AggregateId = id, PayloadVersion = 1, Payload = JsonSerializer.Serialize(new { registrationId = id, companyId = company.CompanyId, applicantAccountId = registration.ApplicantAccountId, approvedAt = now, lifecycleVersion = checked(company.Version + 1) }), OccurredAt = now, Status = OutboxStatus.PENDING });
            }

            // The applicant learns the review result by e-mail even with the app closed; committed with the decision.
            if (target is BusinessRegistrationStatus.APPROVED or BusinessRegistrationStatus.NEED_MORE_INFO)
                store.Add(MembershipNotifications.Registration(registration, now));
            await store.SaveAsync(ct);
            return await actions.ViewAsync(registration, company, ct);
        }, ct);
    }
}
