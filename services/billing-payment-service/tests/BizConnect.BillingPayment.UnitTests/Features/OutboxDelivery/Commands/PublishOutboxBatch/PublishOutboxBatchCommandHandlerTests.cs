using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.OutboxDelivery.Commands.PublishOutboxBatch;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.OutboxDelivery.Commands.PublishOutboxBatch;

public sealed class PublishOutboxBatchCommandHandlerTests
{
    private sealed class Outbox : IOutboxStore
    {
        public readonly Queue<OutboxMessage> Pending = new();
        public async Task<bool> ProcessNextAsync(DateTimeOffset now, Func<OutboxMessage, CancellationToken, Task> operation, CancellationToken ct)
        {
            if (!Pending.TryDequeue(out var row))
                return false;
            await operation(row, ct);
            return true;
        }
    }

    private sealed class Broker : IEventTransport
    {
        public bool Configured { get; set; } = true;
        public PublishOutcome Outcome { get; set; } = PublishOutcome.Acknowledged;
        public Exception? Failure { get; set; }
        public readonly List<IntegrationEnvelope> Published = new();
        public Task<bool> ReadyAsync(CancellationToken ct) => Task.FromResult(Configured);
        public Task<PublishOutcome> PublishAsync(IntegrationEnvelope envelope, CancellationToken ct)
        {
            if (Failure is not null)
                throw Failure;
            Published.Add(envelope);
            return Task.FromResult(Outcome);
        }
    }

    private readonly Outbox _outbox = new();
    private readonly Broker _broker = new();

    private OutboxMessage Queue(string type = "billing.invoice.status_changed.v1", string payload = "{\"invoiceId\":\"x\"}", int retries = 0)
    {
        var row = new OutboxMessage
        {
            EventId = Guid.NewGuid(), EventType = type, PayloadVersion = 1, Payload = payload, OccurredAt = TestData.T0.AddMinutes(-1),
            AggregateType = "Invoice", AggregateId = Guid.NewGuid(), Status = OutboxStatus.PENDING, RetryCount = retries
        };
        _outbox.Pending.Enqueue(row);
        return row;
    }

    private Task<int> Publish(int batch = 10, RetrySettings? retry = null, int timeout = 5) =>
        new PublishOutboxBatchCommandHandler(_outbox, _broker, new FixedClock()).Handle(new(batch, retry ?? new RetrySettings(MaxAttempts: 3), timeout), default);

    [Fact]
    public async Task AcknowledgedEventIsMarkedPublished()
    {
        var row = Queue();

        Assert.Equal(1, await Publish());

        Assert.Equal((OutboxStatus.PUBLISHED, TestData.T0, null), (row.Status, row.PublishedAt, row.LastError));
        Assert.Equal(row.EventId, Assert.Single(_broker.Published).EventId);
    }

    [Fact]
    public async Task BatchStopsAtItsSize()
    {
        Queue(); Queue(); Queue();

        Assert.Equal(2, await Publish(batch: 2));
        Assert.Single(_outbox.Pending);
    }

    [Fact]
    public async Task UnavailableBrokerSchedulesRetry()
    {
        var row = Queue();
        _broker.Outcome = PublishOutcome.Unavailable;

        await Publish();

        Assert.Equal((OutboxStatus.PENDING, 1), (row.Status, row.RetryCount));
        Assert.Equal(TestData.T0.AddSeconds(2), DeliveryRules.NextAttempt(row.LastError));
        Assert.Contains("BROKER_UNAVAILABLE", row.LastError);
    }
}
