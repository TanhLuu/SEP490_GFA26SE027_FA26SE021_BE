using BizConnect.BillingPayment.Application.IntegrationEvents;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.OutboxDelivery.Commands.PublishOutboxBatch;
public sealed record PublishOutboxBatchCommand(int BatchSize, RetrySettings Retry, int TimeoutSeconds) : IRequest<int>;
