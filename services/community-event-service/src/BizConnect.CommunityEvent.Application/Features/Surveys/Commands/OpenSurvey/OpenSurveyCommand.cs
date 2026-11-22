using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.OpenSurvey;
public sealed record OpenSurveyCommand(Guid TenantId, Guid Id) : ICommand<SurveyDto>;
