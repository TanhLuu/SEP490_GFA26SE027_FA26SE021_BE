using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;

namespace BizConnect.PlatformTenant.UnitTests.Features.BillingInbox.Commands.ProcessBillingInbox;

/// <summary>
/// Distinguish retryable processing failures from wrong event types and caller cancellation.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ProcessBillingInboxCommandHandlerTests
{
    private readonly FakeIntegrationTransport _transport = new();

    private Task Process(ProcessBillingInboxCommand request, CancellationToken ct = default) =>
        new ProcessBillingInboxCommandHandler(_transport).Handle(request, ct);

    [Fact]
    public async Task ProcessesPayloadOnce()
    {
        await Process(new("payload"));

        Assert.Equal("payload", Assert.Single(_transport.Processed));
        Assert.Empty(_transport.Retried);
    }

    [Fact]
    public async Task EmptyPayloadBoundaryIsForwarded()
    {
        await Process(new(""));
        Assert.Equal("", Assert.Single(_transport.Processed));
    }

    [Theory]
    [MemberData(nameof(RetryableFailures))]
    public async Task NonEventFailuresAreRecordedForDurableRetry(Exception failure)
    {
        _transport.Failure = failure;

        await Process(new("payload"));

        Assert.Equal("payload", Assert.Single(_transport.Retried));
    }

    public static TheoryData<Exception> RetryableFailures() =>
        [new HttpRequestException("billing"), new TimeoutException(), new InvalidOperationException("database"), new OperationCanceledException()];

    [Theory]
    [MemberData(nameof(PermanentFailures))]
    public async Task WrongEventsAreRejectedWithoutRetry(Exception failure)
    {
        _transport.Failure = failure;

        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => Process(new("payload")));

        Assert.Same(failure, thrown);
        Assert.Empty(_transport.Retried);
    }

    public static TheoryData<Exception> PermanentFailures() =>
        [new System.Text.Json.JsonException(), new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("invalid"),
            new BizConnect.PlatformTenant.Application.Common.ConflictException("conflict"), new BizConnect.PlatformTenant.Domain.Rules.DomainValidationException("invalid")];

    [Fact]
    public async Task CallerCancellationIsNotRecordedAsRetry()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        _transport.Failure = new OperationCanceledException(cancelled.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Process(new("payload"), cancelled.Token));

        Assert.Empty(_transport.Retried);
    }

    [Fact]
    public async Task NullTransportThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new ProcessBillingInboxCommandHandler(null!).Handle(new("payload"), default));
    }
}
