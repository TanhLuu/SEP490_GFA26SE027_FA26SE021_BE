using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;
public sealed class UploadRegistrationDocumentCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<global::BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument.UploadRegistrationDocumentCommand, BusinessRegistrationDocument>
{
    public async Task<BusinessRegistrationDocument> Handle(global::BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument.UploadRegistrationDocumentCommand r, CancellationToken ct)
    {
        var id = r.Id;
        var version = r.Version;
        var documentType = r.Type;
        var fileName = r.Name;
        var contentType = r.ContentType;
        var content = r.Content;
        var registration = await LoadAsync(id, false, ct);
        Rules.Version(registration.Version, version);
        Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName) && fileName.Length <= 255, 400, "INVALID_DOCUMENT_METADATA");
        await DocumentTypeCatalogContext.RequireActiveAsync(store, documentType, ct);
        Rules.Require(await queries.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentType == documentType, ct) == 0, 409, "DOCUMENT_TYPE_ALREADY_UPLOADED");
        var stored = await storage.PutAsync("registration", id, content, contentType, ct);
        try
        {
            return await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Registrations.Commands.RegistrationAddDocument.RegistrationAddDocumentCommand(id, new DocumentInput { Version = version, DocumentType = documentType, FileName = Path.GetFileName(fileName.Replace('\\', '/')), ObjectKey = stored.ObjectKey, ContentType = stored.ContentType, ChecksumSha256 = stored.ChecksumSha256 }), ct);
        }
        catch
        {
            await storage.DeleteAsync("registration", id, stored.ObjectKey, CancellationToken.None);
            throw;
        }
    }
}
