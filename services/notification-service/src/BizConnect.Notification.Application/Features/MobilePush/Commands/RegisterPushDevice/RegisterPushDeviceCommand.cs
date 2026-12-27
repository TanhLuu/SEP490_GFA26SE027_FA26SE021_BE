using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.RegisterPushDevice;

public sealed record RegisterPushDeviceCommand(Guid AccountId, RegisterPushDeviceRequest Request, Guid? SessionId = null) : ICommand<PushDeviceRegistration>;
