using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
public sealed class KnowledgeDownloadQueryHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeDownloadQuery, KnowledgeFileDownload>
{
    public async Task<KnowledgeFileDownload> Handle(KnowledgeDownloadQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var document = request.document;
        await actor.AssociationAsync(tenant, ct);
        var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct) ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
        var content = row.OriginalFileContent ?? throw new BusinessException(409, "KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE");
        var type = Path.GetExtension(row.OriginalFileName).ToLowerInvariant() switch
        {
            ".txt" => "text/plain",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream",
        };
        return new(content, type, row.OriginalFileName);
    }
}
