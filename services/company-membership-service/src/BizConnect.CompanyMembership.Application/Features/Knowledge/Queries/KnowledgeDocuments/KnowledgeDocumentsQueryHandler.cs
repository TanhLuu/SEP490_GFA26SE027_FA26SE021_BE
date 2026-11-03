using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
public sealed class KnowledgeDocumentsQueryHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeDocumentsQuery, IReadOnlyList<KnowledgeDocumentView>>
{
    public async Task<IReadOnlyList<KnowledgeDocumentView>> Handle(KnowledgeDocumentsQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        await actor.AssociationAsync(tenant, ct);
        return (await knowledgeStore.KnowledgeDocumentsAsync(tenant, ct)).OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.DocumentId).ToArray();
    }
}
