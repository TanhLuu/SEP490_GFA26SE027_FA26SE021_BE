using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailDeliveries.Commands.DeliverEmail;

/// <summary>Renders emails safely, prevents duplicate delivery per request id, and refuses invalid requests before claiming.</summary>
[Trait("Scope", "Core")]
public sealed class DeliverEmailCommandHandlerTests
{
    private readonly FakeEmailDeliveryStore _store = new();
    private readonly FakeEmailTransport _transport = new();

    private Task<EmailDeliveryResult> Deliver(EmailDeliveryRequest request) =>
        new DeliverEmailCommandHandler(_store, new SafeTemplateRenderer(), _transport).Handle(new DeliverEmailCommand(request), default);

    private async Task Refused(EmailDeliveryRequest request, string code)
    {
        Assert.Equal(code, (await Deliver(request)).Code);
        Assert.Empty(_store.Claims);
        Assert.Empty(_transport.Sent);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SendsRenderedEmail()
    {
        // Arrange
        var request = TestData.Delivery();

        // Act
        var result = await Deliver(request);

        // Assert
        Assert.Equal((DeliveryStatus.SENT, "SMTP_ACCEPTED"), (result.Status, result.Code));
        var sent = Assert.Single(_transport.Sent);
        Assert.Contains("href=\"https://app.bizconnect.vn/reset?code=123456\"", sent.HtmlBody);
        Assert.Contains("123456", sent.HtmlBody);
        Assert.Single(_store.Completions);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RepeatedRequestIsNotSentTwice()
    {
        // Arrange
        var request = TestData.Delivery();
        var earlier = new EmailDeliveryResult(request.RequestId, Guid.NewGuid(), DeliveryStatus.SENT, "SMTP_ACCEPTED");
        _store.Done[request.RequestId] = earlier;

        // Act
        var result = await Deliver(request);

        // Assert: idempotent replay returns prior result without sending again.
        Assert.Equal(earlier, result);
        Assert.Empty(_transport.Sent);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task UnsafeActionUrlIsRefusedBeforeClaimingOrSending()
    {
        // Arrange: javascript: URL violates safe email rendering rules.
        var request = TestData.Delivery(new("displayName", "An"), new("code", "123456"),
            new("actionUrl", "javascript:alert(1)"), new("expiresAt", "10:00"));

        // Act & Assert
        return Refused(request, "EMAIL_TEMPLATE_VARIABLE_INVALID");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task TransportExceptionMarksAttemptFailedWithoutPropagating()
    {
        // Arrange
        _transport.Failure = new InvalidOperationException("SMTP socket closed");
        var request = TestData.Delivery();

        // Act
        var result = await Deliver(request);

        // Assert: provider exception is recorded as FAILED without leaking transient content.
        Assert.Equal((DeliveryStatus.FAILED, "SMTP_PROVIDER_ERROR"), (result.Status, result.Code));
        Assert.Single(_store.Completions);
    }
}
