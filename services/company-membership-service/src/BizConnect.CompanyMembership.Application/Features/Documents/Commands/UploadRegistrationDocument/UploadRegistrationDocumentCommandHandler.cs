using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;
public sealed class UploadRegistrationDocumentCommandHandler(RegistrationActions actions, ICompanyDataStore store, IDocumentStorage storage, ICompanyQueryStore queries) : IRequestHandler<UploadRegistrationDocumentCommand, BusinessRegistrationDocumentView>
{
    public async Task<BusinessRegistrationDocumentView> Handle(UploadRegistrationDocumentCommand r, CancellationToken ct)
    {
        var result = await HandleCoreAsync(r, ct);
        return BusinessRegistrationDocumentView.From(result);
    }

    private async Task<BusinessRegistrationDocument> HandleCoreAsync(UploadRegistrationDocumentCommand r, CancellationToken ct)
    {
        var id = r.Id;
        var version = r.Version;
        var documentType = r.Type;
        var fileName = r.Name;
        var contentType = r.ContentType;
        var content = r.Content;
        var registration = await actions.LoadAsync(id, false, ct);
        Rules.Version(registration.Version, version);
        Rules.Require(BusinessRegistrationRules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName) && fileName.Length <= 255, 400, "INVALID_DOCUMENT_METADATA");
        await DocumentTypeCatalogActions.RequireActiveAsync(store, documentType, ct);
        Rules.Require(await queries.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentType == documentType && x.RemovedAt == null, ct) < DocumentEvidence.MaximumFilesPerType, 409, "DOCUMENT_TYPE_FILE_LIMIT_REACHED");
        var stored = await storage.PutAsync("registration", id, content, contentType, ct);
        try
        {
            return await actions.RegistrationAddDocumentAsync(id, new DocumentInput { Version = version, DocumentType = documentType, FileName = Path.GetFileName(fileName.Replace('\\', '/')), ObjectKey = stored.ObjectKey, ContentType = stored.ContentType, ChecksumSha256 = stored.ChecksumSha256 }, ct);
        }
        catch
        {
            await storage.DeleteAsync("registration", id, stored.ObjectKey, CancellationToken.None);
            throw;
        }
    }
}
