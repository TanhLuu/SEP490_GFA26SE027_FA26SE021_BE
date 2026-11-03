using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
public sealed class KnowledgeSavePolicyCommandHandler(AssociationKnowledgeActions associationKnowledgeActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<KnowledgeSavePolicyCommand, AiPolicyView>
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
            var defaults = await associationKnowledgeActions.KnowledgeResolvePolicyAsync(null, ct);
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
