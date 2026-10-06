using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.EmailDelivery;

namespace BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;

public sealed record DeliverEmailCommand(EmailDeliveryRequest Request) : ICommand<EmailDeliveryResult>;
