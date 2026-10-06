using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.DeliveryOperations.Commands.Inbox;

public sealed record InboxCommand(
    Guid Id) : ICommand<Unit>;
