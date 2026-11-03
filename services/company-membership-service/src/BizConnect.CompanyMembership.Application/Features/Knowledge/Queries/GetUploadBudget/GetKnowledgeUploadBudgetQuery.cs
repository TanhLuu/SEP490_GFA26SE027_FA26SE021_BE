using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.GetUploadBudget;
public sealed record GetKnowledgeUploadBudgetQuery(Guid TenantId, long? ContentLength) : IRequest<KnowledgeUploadBudgetView>;
public sealed record KnowledgeUploadBudgetView(long MaximumFileBytes, long MaximumRequestBytes);
