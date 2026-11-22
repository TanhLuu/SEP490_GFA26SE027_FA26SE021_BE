using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CloseSurvey;
public sealed record CloseSurveyCommand(Guid TenantId, Guid Id) : ICommand<SurveyDto>;
