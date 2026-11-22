using MediatR;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries;

public sealed record AssistantDocumentsQuery(Guid CompanyId, Guid TenantId) : IRequest<IReadOnlyList<AssistantDocumentView>>;

public sealed class AssistantDocumentsQueryHandler(IBusinessActor actor, ICompanyDataStore store,
    IKnowledgeDocumentStore documents, TimeProvider clock)
    : IRequestHandler<AssistantDocumentsQuery, IReadOnlyList<AssistantDocumentView>>
{
    public async Task<IReadOnlyList<AssistantDocumentView>> Handle(AssistantDocumentsQuery query, CancellationToken ct)
    {
        await AssistantMemberAccess.RequireAsync(actor, store, query.CompanyId, query.TenantId, clock.GetUtcNow(), ct);
        return (await documents.KnowledgeDocumentsAsync(query.TenantId, ct))
            .Where(x => x.TenantId == query.TenantId && x.Status == KnowledgeDocumentStatus.ACTIVE)
            .OrderBy(x => x.Title).ThenBy(x => x.DocumentId)
            .Select(x => new AssistantDocumentView(x.DocumentId, x.Title, x.SourceVersion)).ToArray();
    }
}
