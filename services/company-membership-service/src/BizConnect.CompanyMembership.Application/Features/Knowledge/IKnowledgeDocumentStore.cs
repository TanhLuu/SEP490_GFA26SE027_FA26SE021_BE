using System.Linq.Expressions;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public interface IKnowledgeDocumentStore
{
    Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct);
}
