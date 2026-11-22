using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyTextAnswers;
public sealed record GetSurveyTextAnswersQuery(Guid TenantId, Guid Id, Guid QuestionId, PageRequest Page) : IQuery<PageResult<SurveyTextAnswer>>;
