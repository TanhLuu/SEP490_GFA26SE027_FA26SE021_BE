using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries;

public sealed record AssistantDocumentContent(Guid DocumentId, string Title, int SourceVersion, string Text);
public sealed record AssistantDocumentContentQuery(Guid CompanyId, Guid TenantId, Guid DocumentId) : IRequest<AssistantDocumentContent>;

public sealed class AssistantDocumentContentQueryHandler(IBusinessActor actor, ICompanyDataStore store,
    IAiKnowledgeClient files, TimeProvider clock) : IRequestHandler<AssistantDocumentContentQuery, AssistantDocumentContent>
{
    public async Task<AssistantDocumentContent> Handle(AssistantDocumentContentQuery query, CancellationToken ct)
    {
        await AssistantMemberAccess.RequireAsync(actor, store, query.CompanyId, query.TenantId, clock.GetUtcNow(), ct);
        var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == query.TenantId
            && x.DocumentId == query.DocumentId && x.Status == KnowledgeDocumentStatus.ACTIVE, ct)
            ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
        var bytes = row.OriginalFileContent ?? throw new BusinessException(409, "KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE");
        var version = row.Version;
        using var stream = new MemoryStream(bytes, writable: false);
        var text = await files.PreviewAsync(row.TenantId, row.DocumentId, row.SourceVersion, row.Title, row.OriginalFileName, stream, ct);
        await AssistantMemberAccess.RequireAsync(actor, store, query.CompanyId, query.TenantId, clock.GetUtcNow(), ct);
        if (await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == query.TenantId
            && x.DocumentId == query.DocumentId && x.Status == KnowledgeDocumentStatus.ACTIVE && x.Version == version, ct) is null)
            throw new BusinessException(409, "KNOWLEDGE_DOCUMENT_CHANGED");
        return new(row.DocumentId, row.Title, row.SourceVersion, text);
    }
}
