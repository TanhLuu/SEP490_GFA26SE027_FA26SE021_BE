using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy;
public sealed class KnowledgeResetPolicyCommandHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeResetPolicyCommand, bool>
{
    public Task<bool> Handle(KnowledgeResetPolicyCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var version = request.version;
        return store.SerializedAsync(tenant, async () =>
        {
            await actor.AssociationAsync(tenant, ct);
            var row = await store.FindAsync<AssociationAiPolicy>(x => x.TenantId == tenant, ct);
            if (row is not null)
            {
                Rules.Version(row.Version, version);
                store.Remove(row);
                await store.SaveAsync(ct);
            }

            return true;
        }, ct);
    }
}
