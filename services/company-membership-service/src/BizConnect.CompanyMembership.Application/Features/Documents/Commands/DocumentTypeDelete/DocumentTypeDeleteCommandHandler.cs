using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;
public sealed class DocumentTypeDeleteCommandHandler(DocumentTypeCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, ICompanyQueryStore queries) : IRequestHandler<DocumentTypeDeleteCommand>
{
    public async Task Handle(DocumentTypeDeleteCommand request, CancellationToken ct)
    {
        var id = request.id;
        var input = request.input;
        await actor.SuperAdminAsync(ct);
        await store.SerializedAsync(DocumentTypeCatalogActions.LockId, async () =>
        {
            var item = await actions.FindAsync(id, ct);
            Rules.Version(item.Version, input.Version);
            Rules.Require(!item.IsRequired && !item.RequiredForAssociation, 409, "REQUIRED_DOCUMENT_TYPE_PROTECTED");
            Rules.Require(await queries.CountAsync<BusinessRegistrationDocument>(x => x.DocumentType == item.Code, ct) == 0, 409, "DOCUMENT_TYPE_IN_USE");
            Rules.Require(await DocumentTypeCatalogActions.OpenRequestsAsync(store, item.Code, ct) == 0, 409, "DOCUMENT_TYPE_REQUESTED");
            store.Remove(item);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
