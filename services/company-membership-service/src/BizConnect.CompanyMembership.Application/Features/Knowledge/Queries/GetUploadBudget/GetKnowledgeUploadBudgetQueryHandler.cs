using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.GetUploadBudget;
public sealed class GetKnowledgeUploadBudgetQueryHandler(IAssociationKnowledgeOptions options, IBusinessActor actor) : IRequestHandler<GetKnowledgeUploadBudgetQuery, KnowledgeUploadBudgetView>
{
    public async Task<KnowledgeUploadBudgetView> Handle(GetKnowledgeUploadBudgetQuery request, CancellationToken ct)
    {
        await actor.AssociationAsync(request.TenantId, ct);
        var maximum = checked(options.MaxFileBytes + options.RequestOverheadBytes);
        Rules.Require(request.ContentLength is null || request.ContentLength <= maximum, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        return new(options.MaxFileBytes, maximum);
    }
}
