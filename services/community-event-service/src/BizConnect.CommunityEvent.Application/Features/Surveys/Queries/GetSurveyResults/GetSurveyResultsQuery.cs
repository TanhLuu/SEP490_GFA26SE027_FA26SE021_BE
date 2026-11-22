using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
public sealed record GetSurveyResultsQuery(Guid TenantId, Guid Id) : IQuery<SurveyResults>;
