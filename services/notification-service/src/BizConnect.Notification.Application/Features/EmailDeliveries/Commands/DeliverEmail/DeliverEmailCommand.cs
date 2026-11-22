using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;

public sealed record DeliverEmailCommand(EmailDeliveryRequest Request) : ICommand<EmailDeliveryResult>;
