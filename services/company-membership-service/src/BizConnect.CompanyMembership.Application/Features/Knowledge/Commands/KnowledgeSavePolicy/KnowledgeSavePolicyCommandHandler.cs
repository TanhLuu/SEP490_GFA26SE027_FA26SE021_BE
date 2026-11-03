using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
public sealed class KnowledgeSavePolicyCommandHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeSavePolicyCommand, AiPolicyView>
{
    public Task<AiPolicyView> Handle(KnowledgeSavePolicyCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var input = request.input;
        return store.SerializedAsync<AiPolicyView>(tenant, async () =>
        {
            await actor.AssociationAsync(tenant, ct);
            var key = tenant.ToString("D");
            var row = await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == key, ct);
            var defaults = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeResolvePolicy.KnowledgeResolvePolicyQuery(null), ct);
            if (row is not null)
                Rules.Version(row.Version, input.Version);
            row ??= new AssociationAiPolicy
            {
                ScopeKey = key,
                TenantId = tenant
            };
            if (await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == key, ct)is null)
                store.Add(row);
            row.Disclaimer = input.Disclaimer.Trim();
            row.NoEvidenceMessage = input.NoEvidenceMessage?.Trim() ?? defaults.NoEvidenceMessage;
            Rules.Require(!string.IsNullOrWhiteSpace(row.NoEvidenceMessage), 400, "INVALID_AI_POLICY");
            row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct);
            return new(row.Disclaimer, row.NoEvidenceMessage, false, row.Version);
        }, ct);
    }
}
