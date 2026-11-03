using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.RegistrationAddDocument;
public sealed class RegistrationAddDocumentCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<RegistrationAddDocumentCommand, BusinessRegistrationDocument>
{
    public async Task<BusinessRegistrationDocument> Handle(RegistrationAddDocumentCommand request, CancellationToken ct)
    {
        var id = request.id;
        var input = request.input;
        return await store.SerializedAsync(DocumentTypeCatalogContext.LockId, async () =>
        {
            var registration = await LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            Rules.Require(!string.IsNullOrWhiteSpace(input.FileName) && input.FileName.Length <= 255 && !input.FileName.Any(char.IsControl), 400, "INVALID_DOCUMENT_METADATA");
            await DocumentTypeCatalogContext.RequireActiveAsync(store, input.DocumentType, ct);
            Rules.Require(await queries.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentType == input.DocumentType, ct) == 0, 409, "DOCUMENT_TYPE_ALREADY_UPLOADED");
            var file = await storage.ReadAsync("registration", id, input.ObjectKey, input.ChecksumSha256, input.FileName, ct);
            await DocumentEvidence.EnsureUploadLimitAsync(store, storage, id, file, ct);
            var document = new BusinessRegistrationDocument
            {
                DocumentId = Guid.NewGuid(),
                RegistrationId = id,
                DocumentType = input.DocumentType,
                FileName = file.FileName,
                ObjectKey = input.ObjectKey,
                ContentType = file.ContentType,
                ChecksumSha256 = input.ChecksumSha256,
                UploadedAt = clock.GetUtcNow()
            };
            registration.UpdatedAt = clock.GetUtcNow();
            store.Touch(registration);
            store.Add(document);
            await store.SaveAsync(ct);
            return document;
        }, ct);
    }
}
