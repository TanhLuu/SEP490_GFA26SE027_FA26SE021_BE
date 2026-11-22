using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.SubmitSurveyResponse;
public sealed record SubmitSurveyResponseCommand(Guid TenantId, Guid Id, SurveySubmitRequest Request) : ICommand<SurveySubmissionReceipt>;
