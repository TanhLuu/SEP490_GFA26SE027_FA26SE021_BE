using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Surveys;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
public sealed record ResolveSurveyReaderQuery(Guid TenantId) : IRequest<ContentReaderContext>, IInternalCommunityRequest;
