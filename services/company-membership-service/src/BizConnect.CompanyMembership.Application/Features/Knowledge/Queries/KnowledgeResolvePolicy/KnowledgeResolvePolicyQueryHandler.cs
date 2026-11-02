using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeResolvePolicy;
public sealed class KnowledgeResolvePolicyQueryHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeResolvePolicyQuery, AiPolicyView>
{
    public Task<AiPolicyView> Handle(KnowledgeResolvePolicyQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        return ResolvePolicyAsync(store, tenant, ct);
    }
}
