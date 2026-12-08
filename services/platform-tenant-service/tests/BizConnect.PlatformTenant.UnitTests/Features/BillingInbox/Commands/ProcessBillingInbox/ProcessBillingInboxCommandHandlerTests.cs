using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;

namespace BizConnect.PlatformTenant.UnitTests.Features.BillingInbox.Commands.ProcessBillingInbox;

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

    [Fact]
    public async Task NullTransportThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new ProcessBillingInboxCommandHandler(null!).Handle(new("payload"), default));
    }
}
