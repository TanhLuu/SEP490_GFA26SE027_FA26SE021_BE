using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyParticipation;
public sealed record GetSurveyParticipationQuery(Guid TenantId, Guid Id) : IQuery<SurveyParticipationDto>;
