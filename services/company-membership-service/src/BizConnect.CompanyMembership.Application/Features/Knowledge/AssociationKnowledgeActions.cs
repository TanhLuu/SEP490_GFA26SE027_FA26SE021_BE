using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed class AssociationKnowledgeActions(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly IAiKnowledgeClient client = client;
    private readonly IAssociationKnowledgeOptions options = options;
    private readonly TimeProvider clock = clock;
    private readonly ICompanyQueryStore queries = queries;
    private readonly IKnowledgeDocumentStore knowledgeStore = knowledgeStore;
    public static async Task<AiPolicyView> ResolvePolicyAsync(ICompanyDataStore store, Guid? tenant, CancellationToken ct)
    {
        var own = tenant is { } id ? await store.FindAsync<AssociationAiPolicy>(x => x.TenantId == id, ct) : null;
        var platform = await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == "PLATFORM", ct) ?? throw new BusinessException(503, "AI_POLICY_NOT_CONFIGURED");
        var effective = own ?? platform;
        return new(effective.Disclaimer, effective.NoEvidenceMessage, tenant is not null && own is null, tenant is null ? platform.Version : own?.Version);
    }

    public Task<bool> FailAsync(Guid tenant, Guid document, int sourceVersion, string code, CancellationToken ct) => store.SerializedAsync(tenant, async () =>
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
    public static bool Deleting(AssociationKnowledgeDocument row) => row.FailureCode is DeletePending or DeleteIncomplete;
    // An unsuccessful activation does not discard a previously indexed document. Keep the last
    // confirmed state so the administrator can reload and retry the same idempotent AI command.
    public Task<bool> RestoreActivationAsync(Guid tenant, Guid document, int sourceVersion, long pendingVersion, KnowledgeDocumentStatus previousStatus, string failureCode) => store.SerializedAsync(tenant, async () =>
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

    /// <summary>Formerly the internal request KnowledgeResolvePolicyQuery.</summary>
    public Task<AiPolicyView> KnowledgeResolvePolicyAsync(Guid? tenant, CancellationToken ct){
        return AssociationKnowledgeActions.ResolvePolicyAsync(store, tenant, ct);
    }

    /// <summary>Formerly the internal request KnowledgeValidateUploadCommand.</summary>
    public Task KnowledgeValidateUploadAsync(string title, string filename, long bytes, CancellationToken ct){
        Rules.Require(!string.IsNullOrWhiteSpace(title) && title.Length <= 256, 400, "KNOWLEDGE_DOCUMENT_INVALID");
        Rules.Require(bytes > 0 && bytes <= options.MaxFileBytes, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        Rules.Require(filename.Length is> 0 and <= 255 && Path.GetFileName(filename) == filename && !filename.Contains('\\') && !filename.Any(char.IsControl) && options.AllowedFileTypes.Contains(Path.GetExtension(filename).ToLowerInvariant()), 415, "KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED");
        return Task.CompletedTask;
    }
}
