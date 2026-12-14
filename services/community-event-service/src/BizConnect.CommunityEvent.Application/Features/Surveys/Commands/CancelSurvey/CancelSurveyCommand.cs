using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
public sealed record CancelSurveyCommand(Guid TenantId, Guid Id, string? Reason = null) : ICommand<SurveyDto>;
