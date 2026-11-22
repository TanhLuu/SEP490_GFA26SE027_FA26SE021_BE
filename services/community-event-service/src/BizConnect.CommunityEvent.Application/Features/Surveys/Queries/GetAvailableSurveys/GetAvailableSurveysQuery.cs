using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;
public sealed record GetAvailableSurveysQuery(Guid TenantId, PageRequest Page, string? View = null) : IQuery<PageResult<SurveySummary>>;
