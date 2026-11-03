using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
public sealed class KnowledgeDocumentsQueryHandler(IBusinessActor actor, IKnowledgeDocumentStore knowledgeStore) : IRequestHandler<KnowledgeDocumentsQuery, IReadOnlyList<KnowledgeDocumentView>>
{
    public async Task<IReadOnlyList<KnowledgeDocumentView>> Handle(KnowledgeDocumentsQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        await actor.AssociationAsync(tenant, ct);
        return (await knowledgeStore.KnowledgeDocumentsAsync(tenant, ct)).OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.DocumentId).ToArray();
    }
}
