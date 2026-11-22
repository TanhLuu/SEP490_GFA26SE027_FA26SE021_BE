using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.IssueStepUp;

public sealed record IssueStepUpCommand(Guid AccountId, Guid SessionId, StepUpRequest Request) : ICommand<StepUpResult>;
