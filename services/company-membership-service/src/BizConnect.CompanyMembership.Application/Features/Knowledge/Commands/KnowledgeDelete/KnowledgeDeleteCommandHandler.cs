using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete;
public sealed class KnowledgeDeleteCommandHandler(AssociationKnowledgeActions actions, ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock) : IRequestHandler<KnowledgeDeleteCommand>
{
    public async Task Handle(KnowledgeDeleteCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var document = request.document;
        var version = request.version;
        await actor.AssociationAsync(tenant, ct);
        await store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct) ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
            Rules.Version(row.Version, version);
            Rules.Require(row.Status != KnowledgeDocumentStatus.PROCESSING || row.UpdatedAt + options.ProcessingLease <= clock.GetUtcNow(), 409, "KNOWLEDGE_DOCUMENT_PROCESSING");
            row.Status = KnowledgeDocumentStatus.INACTIVE;
            row.FailureCode = AssociationKnowledgeActions.DeletePending;
            row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct);
            return true;
        }, ct);
        try
        {
            await client.PurgeAsync(tenant, document, ct);
        }
        catch (Exception error)when (error is BusinessException or OperationCanceledException or HttpRequestException)
        {
            await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
                if (row is not null && AssociationKnowledgeActions.Deleting(row))
                {
                    row.FailureCode = AssociationKnowledgeActions.DeleteIncomplete;
                    row.UpdatedAt = clock.GetUtcNow();
                    await store.SaveAsync(CancellationToken.None);
                }

                return true;
            }, CancellationToken.None);
            if (error is OperationCanceledException && ct.IsCancellationRequested)
                throw;
            throw new BusinessException(503, AssociationKnowledgeActions.DeleteIncomplete);
        }

        try
        {
            await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
                if (row is not null && AssociationKnowledgeActions.Deleting(row))
                {
                    store.Remove(row);
                    await store.SaveAsync(CancellationToken.None);
                }

                return true;
            }, CancellationToken.None);
        }
        catch (Exception error)when (error is not OperationCanceledException)
        {
            // AI already removed the data (and left its tombstone). The row keeps its "delete pending" mark, so the
            // administrator sees an unfinished deletion and retrying completes it: the AI purge is idempotent.
            throw new BusinessException(503, AssociationKnowledgeActions.DeleteIncomplete);
        }
    }
}
