using MediatR;

using BizConnect.CompanyMembership.Application.Features.Insights;
namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed record ReadInsightEvidenceQuery(Guid? Tenant, string Channel, Guid? After, int Size) : IRequest<InsightEvidencePage>;
