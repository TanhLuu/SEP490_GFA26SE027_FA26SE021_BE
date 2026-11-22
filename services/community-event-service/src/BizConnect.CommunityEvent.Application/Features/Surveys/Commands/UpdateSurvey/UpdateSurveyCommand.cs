using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
public sealed record UpdateSurveyCommand(Guid TenantId, Guid Id, SurveyWriteRequest Request) : ICommand<SurveyDto>;
