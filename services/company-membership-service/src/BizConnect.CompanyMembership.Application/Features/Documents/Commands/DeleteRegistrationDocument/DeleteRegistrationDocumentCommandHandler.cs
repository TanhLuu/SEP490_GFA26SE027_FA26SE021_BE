using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;
public sealed class DeleteRegistrationDocumentCommandHandler(RegistrationActions actions, ICompanyDataStore store, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries) : IRequestHandler<DeleteRegistrationDocumentCommand>
{
    public async Task Handle(DeleteRegistrationDocumentCommand r, CancellationToken ct)
    {
        var id = r.Id;
        var documentId = r.DocumentId;
        var input = r.Input;
        var key = await store.TransactionAsync(async () =>
        {
            var registration = await actions.LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(BusinessRegistrationRules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            var company = await actions.CompanyAsync(registration, ct);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "LEGAL_IDENTITY_LOCKED");
            var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentId == documentId && x.RemovedAt == null, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
            var lastSubmission = await DocumentEvidence.LastSubmissionAsync(store, registration, ct);
            var now = clock.GetUtcNow();
            if (lastSubmission is { } submitted && document.UploadedAt <= submitted)
                document.RemovedAt = now;
            else
                store.Remove(document);
            registration.UpdatedAt = now;
            store.Touch(registration);
            await store.SaveAsync(ct);
            if (document.RemovedAt is not null) return null;
            return await queries.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.ObjectKey == document.ObjectKey, ct) == 0 ? document.ObjectKey : null;
        }, ct);
        // File removal follows the committed metadata change, so a rollback cannot break a live dossier.
        if (key is not null)
            await storage.DeleteAsync("registration", id, key, CancellationToken.None);
    }
}
