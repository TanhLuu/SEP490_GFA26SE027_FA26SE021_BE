using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
public sealed class KnowledgeLimitsQueryHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeLimitsQuery, object>
{
    public async Task<object> Handle(KnowledgeLimitsQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        await actor.AssociationAsync(tenant, ct);
        return new
        {
            options.MaxFileBytes,
            options.MaxDocumentsPerTenant,
            options.AllowedFileTypes,
            options.MaxPages,
            options.CharactersPerPage
        };
    }
}
