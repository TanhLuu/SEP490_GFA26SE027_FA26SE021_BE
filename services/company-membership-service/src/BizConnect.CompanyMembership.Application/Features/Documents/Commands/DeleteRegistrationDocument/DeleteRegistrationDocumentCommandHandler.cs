using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;
public sealed class DeleteRegistrationDocumentCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<global::BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument.DeleteRegistrationDocumentCommand>
{
    public async Task Handle(global::BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument.DeleteRegistrationDocumentCommand r, CancellationToken ct)
    {
        var id = r.Id;
        var documentId = r.DocumentId;
        var input = r.Input;
        var key = await store.TransactionAsync(async () =>
        {
            var registration = await LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            var company = await CompanyAsync(registration, ct);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "LEGAL_IDENTITY_LOCKED");
            var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
            store.Remove(document);
            registration.UpdatedAt = clock.GetUtcNow();
            store.Touch(registration);
            await store.SaveAsync(ct);
            return await queries.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.ObjectKey == document.ObjectKey, ct) == 0 ? document.ObjectKey : null;
        }, ct);
        // File removal follows the committed metadata change, so a rollback cannot break a live dossier.
        if (key is not null)
            await storage.DeleteAsync("registration", id, key, CancellationToken.None);
    }
}
