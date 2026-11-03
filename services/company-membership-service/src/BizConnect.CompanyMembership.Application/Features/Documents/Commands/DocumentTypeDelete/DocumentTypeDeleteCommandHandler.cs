using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;
public sealed class DocumentTypeDeleteCommandHandler(ICompanyDataStore store, IBusinessActor actor, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null) : DocumentTypeCatalogContext(store, actor, queries, mediator, cache), IRequestHandler<DocumentTypeDeleteCommand>
{
    public async Task Handle(DocumentTypeDeleteCommand request, CancellationToken ct)
    {
        var id = request.id;
        var input = request.input;
        await actor.SuperAdminAsync(ct);
        await store.SerializedAsync(LockId, async () =>
        {
            var item = await FindAsync(id, ct);
            Rules.Version(item.Version, input.Version);
            Rules.Require(!item.IsRequired && !item.RequiredForAssociation, 409, "REQUIRED_DOCUMENT_TYPE_PROTECTED");
            Rules.Require(await queries.CountAsync<BusinessRegistrationDocument>(x => x.DocumentType == item.Code, ct) == 0, 409, "DOCUMENT_TYPE_IN_USE");
            store.Remove(item);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
