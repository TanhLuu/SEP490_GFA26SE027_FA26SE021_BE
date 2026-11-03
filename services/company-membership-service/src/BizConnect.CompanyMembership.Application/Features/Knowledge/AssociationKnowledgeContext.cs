using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public abstract class AssociationKnowledgeContext(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly IAiKnowledgeClient client = client;
    protected readonly IAssociationKnowledgeOptions options = options;
    protected readonly TimeProvider clock = clock;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly IKnowledgeDocumentStore knowledgeStore = knowledgeStore;
    protected readonly MediatR.ISender mediator = mediator;
    public static async Task<AiPolicyView> ResolvePolicyAsync(ICompanyDataStore store, Guid? tenant, CancellationToken ct)
    {
        var own = tenant is { } id ? await store.FindAsync<AssociationAiPolicy>(x => x.TenantId == id, ct) : null;
        var platform = await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == "PLATFORM", ct) ?? throw new BusinessException(503, "AI_POLICY_NOT_CONFIGURED");
        var effective = own ?? platform;
        return new(effective.Disclaimer, effective.NoEvidenceMessage, tenant is not null && own is null, tenant is null ? platform.Version : own?.Version);
    }

    protected Task<bool> FailAsync(Guid tenant, Guid document, int sourceVersion, string code, CancellationToken ct) => store.SerializedAsync(tenant, async () =>
    {
        var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct);
        if (row is not null && row.SourceVersion == sourceVersion && row.Status == KnowledgeDocumentStatus.PROCESSING)
        {
            row.Status = KnowledgeDocumentStatus.FAILED;
            row.FailureCode = code;
            row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct);
        }

        return true;
    }, ct);
    /// <summary>Marks a document being permanently deleted; it is INACTIVE, so it already left the answer sources.</summary>
    public const string DeletePending = "KNOWLEDGE_DOCUMENT_DELETE_PENDING";
    /// <summary>AI removal failed: the document stays (INACTIVE) and can only be deleted again.</summary>
    public const string DeleteIncomplete = "KNOWLEDGE_DOCUMENT_DELETE_INCOMPLETE";
    protected static bool Deleting(AssociationKnowledgeDocument row) => row.FailureCode is DeletePending or DeleteIncomplete;
    // An unsuccessful activation does not discard a previously indexed document. Keep the last
    // confirmed state so the administrator can reload and retry the same idempotent AI command.
    protected Task<bool> RestoreActivationAsync(Guid tenant, Guid document, int sourceVersion, long pendingVersion, KnowledgeDocumentStatus previousStatus, string failureCode) => store.SerializedAsync(tenant, async () =>
    {
        var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
        if (row is not null && row.SourceVersion == sourceVersion && row.Version == pendingVersion && row.Status == KnowledgeDocumentStatus.PROCESSING)
        {
            row.Status = previousStatus;
            row.FailureCode = failureCode;
            row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(CancellationToken.None);
        }

        return true;
    }, CancellationToken.None);
}
