using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurvey;
public sealed record GetSurveyQuery(Guid TenantId, Guid Id) : IQuery<SurveyDto>;
