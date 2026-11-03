using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;
public sealed class KnowledgeSetActiveCommandHandler(AssociationKnowledgeActions actions, ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, TimeProvider clock) : IRequestHandler<KnowledgeSetActiveCommand, KnowledgeDocumentView>
{
    public async Task<KnowledgeDocumentView> Handle(KnowledgeSetActiveCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return KnowledgeDocumentView.From(r);
    }

    private async Task<AssociationKnowledgeDocument> HandleCoreAsync(KnowledgeSetActiveCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var document = request.document;
        var version = request.version;
        var active = request.active;
        await actor.AssociationAsync(tenant, ct);
        var previousStatus = KnowledgeDocumentStatus.PROCESSING;
        var pending = await store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct) ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
            Rules.Version(row.Version, version);
            Rules.Require(!AssociationKnowledgeActions.Deleting(row), 409, "KNOWLEDGE_DOCUMENT_DELETING");
            Rules.Require(row.Status is KnowledgeDocumentStatus.ACTIVE or KnowledgeDocumentStatus.INACTIVE || !active && row.Status == KnowledgeDocumentStatus.FAILED, 409, "KNOWLEDGE_DOCUMENT_NOT_READY");
            previousStatus = row.Status;
            row.Status = KnowledgeDocumentStatus.PROCESSING;
            row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct);
            return row;
        }, ct);
        var pendingVersion = pending.Version;
        var sourceVersion = pending.SourceVersion;
        try
        {
            await client.SetActiveAsync(tenant, document, sourceVersion, active, ct);
            return await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct) ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
                Rules.Version(row.Version, pendingVersion);
                Rules.Require(row.SourceVersion == sourceVersion, 409, "CONCURRENCY_CONFLICT");
                row.Status = active ? KnowledgeDocumentStatus.ACTIVE : KnowledgeDocumentStatus.INACTIVE;
                row.FailureCode = null;
                row.UpdatedAt = clock.GetUtcNow();
                await store.SaveAsync(ct);
                return row;
            }, ct);
        }
        catch (BusinessException error)
        {
            await actions.RestoreActivationAsync(tenant, document, sourceVersion, pendingVersion, previousStatus, error.Code);
            throw;
        }
        catch (OperationCanceledException)
        {
            await actions.RestoreActivationAsync(tenant, document, sourceVersion, pendingVersion, previousStatus, "AI_DOCUMENT_SYNC_UNAVAILABLE");
            throw;
        }
        catch (Exception)
        {
            await actions.RestoreActivationAsync(tenant, document, sourceVersion, pendingVersion, previousStatus, "AI_DOCUMENT_SYNC_UNAVAILABLE");
            throw;
        }
    }
}
