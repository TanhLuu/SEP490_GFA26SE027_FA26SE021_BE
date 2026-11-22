using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;

public sealed record AssistantDocumentView(Guid DocumentId, string Title, int SourceVersion);

public static class AssistantDocumentSelection
{
    public static IReadOnlyList<Guid> Resolve(Guid tenant, IReadOnlyList<Guid>? selected,
        IReadOnlyList<KnowledgeDocumentView> documents)
    {
        var allowed = documents.Where(x => x.TenantId == tenant && x.Status == KnowledgeDocumentStatus.ACTIVE)
            .Select(x => x.DocumentId).ToHashSet();
        if (selected is null) return allowed.Order().ToArray();
        Rules.Require(selected.Count is > 0 and <= 5 && selected.All(x => x != Guid.Empty)
            && selected.Distinct().Count() == selected.Count, 400, "AI_DOCUMENT_SELECTION_REQUIRED");
        Rules.Require(selected.All(allowed.Contains), 409, "AI_DOCUMENT_SELECTION_UNAVAILABLE");
        return selected.Order().ToArray();
    }
}
