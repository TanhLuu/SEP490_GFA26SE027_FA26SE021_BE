using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResponses;
public sealed record GetSurveyResponsesQuery(Guid TenantId, Guid Id, PageRequest Page) : IQuery<PageResult<SurveyResponseDetail>>;
