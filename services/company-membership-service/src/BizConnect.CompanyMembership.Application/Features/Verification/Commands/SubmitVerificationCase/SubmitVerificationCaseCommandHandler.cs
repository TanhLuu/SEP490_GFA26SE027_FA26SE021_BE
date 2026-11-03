using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;
public sealed class SubmitVerificationCaseCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<SubmitVerificationCaseCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(SubmitVerificationCaseCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "INVALID_VERIFICATION_TRANSITION");
            var documents = await store.ListAsync<CompanyVerificationDocument>(x => x.CaseId == caseId, ct);
            if (item.Kind == VerificationCaseKind.CHANGE_REQUEST)
            {
                Rules.Require(HasProposal(item), 400, "CHANGE_REQUEST_EMPTY");
                ValidateMerged(item, company);
                if (item.ProposedTaxId is not null)
                    Rules.Require(!await registrationStore.TaxIdInUseAsync(item.ProposedTaxId, companyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
                if (CompanyVerificationRules.ChangesLegalIdentity(item))
                    Rules.Require(documents.Count > 0, 400, "LEGAL_CHANGE_DOCUMENT_REQUIRED");
            }
            else
            {
                var missing = item.RequestedDocumentTypes.Where(type => documents.All(x => x.DocumentType != type)).ToArray();
                Rules.Require(missing.Length == 0, 400, "REQUESTED_DOCUMENTS_MISSING");
            }

            if (item.SubmittedAt is not null)
            {
                // A case the platform returned (always with a reason) is submitted again only after the owner supplemented it;
                // a request the owner recalled to edit can be sent again as it is.
                var returns = await store.ListAsync<CompanyVerificationHistory>(x => x.CaseId == caseId && x.ToStatus == VerificationCaseStatus.AWAITING_OWNER && x.Reason != null, ct);
                if (returns.Count > 0)
                {
                    var returnedAt = returns.Max(x => x.ChangedAt);
                    Rules.Require(documents.Any(x => x.UploadedAt > returnedAt) || item.UpdatedAt > returnedAt, 400, "VERIFICATION_SUPPLEMENT_REQUIRED");
                }
            }

            var now = clock.GetUtcNow();
            Move(item, VerificationCaseStatus.SUBMITTED, null, now);
            item.SubmittedAt = documents.Select(x => x.UploadedAt).Append(now).Max();
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }
}
