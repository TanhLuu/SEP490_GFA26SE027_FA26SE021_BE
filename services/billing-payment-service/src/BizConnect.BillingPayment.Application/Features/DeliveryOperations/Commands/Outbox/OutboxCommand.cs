using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.DeliveryOperations.Commands.Outbox;

public sealed record OutboxCommand(
    Guid Id) : ICommand<Unit>;
