using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.CompleteInitialPassword;

// Class avoids a generated ToString containing a challenge or password.
public sealed class CompleteInitialPasswordCommand(InitialPasswordRequest request) : ICommand<Unit>
{
    public InitialPasswordRequest Request { get; } = request;
}
