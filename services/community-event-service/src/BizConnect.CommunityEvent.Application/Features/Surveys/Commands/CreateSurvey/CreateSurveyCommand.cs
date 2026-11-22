using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CreateSurvey;
public sealed record CreateSurveyCommand(Guid TenantId, SurveyWriteRequest Request) : ICommand<SurveyDto>;
