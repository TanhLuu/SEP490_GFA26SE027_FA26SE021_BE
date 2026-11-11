using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;

namespace BizConnect.PlatformTenant.UnitTests.Features.BillingInbox.Commands;

// FN-012-03 Track and complete activation
public sealed class ProcessBillingInboxTests
{
    private readonly FakeIntegrationTransport _transport = new();

    private Task Process(ProcessBillingInboxCommand request, CancellationToken ct = default) =>
        new ProcessBillingInboxCommandHandler(_transport).Handle(request, ct);

    [Fact, UnitCase("FN-012-03", "UTCID02", "N", Pre = "Billing event received", Input = "Process the billing inbox",
        Return = "Payload processed once; no retry", Exception = "None")]
    public async Task FN012_03_UTCID02_ProcessesPayloadOnce()
    {
        await Process(new("payload"));

        Assert.Equal("payload", Assert.Single(_transport.Processed));
        Assert.Empty(_transport.Retried);
    }
}
