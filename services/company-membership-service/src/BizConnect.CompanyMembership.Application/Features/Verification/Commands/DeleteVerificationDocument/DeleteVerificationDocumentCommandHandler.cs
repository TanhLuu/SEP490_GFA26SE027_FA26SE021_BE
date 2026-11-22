using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;
public sealed class DeleteVerificationDocumentCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage) : IRequestHandler<DeleteVerificationDocumentCommand>
{
    public async Task Handle(DeleteVerificationDocumentCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var documentId = request.DocumentId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        var key = await store.SerializedAsync(companyId, async () =>
        {
            var(item, _) = await actions.LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
            var document = await store.FindAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
            // Documents already submitted for review stay as evidence of what the platform saw.
            Rules.Require(item.SubmittedAt is null || document.UploadedAt > item.SubmittedAt, 409, "DOCUMENT_ALREADY_SUBMITTED");
            store.Remove(document);
            item.UpdatedAt = clock.GetUtcNow();
            store.Touch(item);
            await store.SaveAsync(ct);
            return document.ObjectKey;
        }, ct);
        await storage.DeleteAsync(CompanyVerificationActions.StorageKind, caseId, key, CancellationToken.None);
    }
}
