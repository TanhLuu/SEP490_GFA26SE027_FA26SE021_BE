using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveys;
public sealed record GetSurveysQuery(Guid TenantId, PageRequest Page, string? Status) : IQuery<PageResult<SurveySummary>>;
