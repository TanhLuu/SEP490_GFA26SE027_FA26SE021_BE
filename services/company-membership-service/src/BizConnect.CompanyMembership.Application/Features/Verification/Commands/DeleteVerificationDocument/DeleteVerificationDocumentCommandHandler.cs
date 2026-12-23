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
            var document = await store.FindAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentId == documentId && x.RemovedAt == null, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
            var now = clock.GetUtcNow();
            // A file the platform already reviewed leaves the current dossier but stays as evidence of that round.
            var reviewed = item.SubmittedAt is { } submitted && document.UploadedAt <= submitted;
            if (reviewed)
                document.RemovedAt = now;
            else
                store.Remove(document);
            // A type the owner chose and emptied before sending leaves the dossier with its last file.
            if (item.SubmittedAt is null && item.RequestedDocumentTypes.Length > 1 && await actions.SelfSubmittedAsync(item, ct) && await store.FindAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentType == document.DocumentType && x.DocumentId != documentId && x.RemovedAt == null, ct) is null)
                item.RequestedDocumentTypes = item.RequestedDocumentTypes.Where(x => x != document.DocumentType).ToArray();
            item.UpdatedAt = now;
            store.Touch(item);
            await store.SaveAsync(ct);
            return reviewed ? null : document.ObjectKey;
        }, ct);
        // File removal follows the committed metadata change, so a rollback cannot break a live dossier.
        if (key is not null)
            await storage.DeleteAsync(CompanyVerificationActions.StorageKind, caseId, key, CancellationToken.None);
    }
}
