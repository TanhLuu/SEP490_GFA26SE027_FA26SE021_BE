using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;

public sealed record RevokeMyDeviceCommand(Guid AccountId, Guid DeviceId) : ICommand<Unit>;
