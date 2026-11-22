using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailDeliveries.Commands.DeliverEmail;

public sealed class DeliverEmailCommandHandlerTests
{
    private readonly FakeEmailDeliveryStore _store = new();
    private readonly FakeEmailTransport _transport = new();

    private Task<EmailDeliveryResult> Deliver(EmailDeliveryRequest request) =>
        new DeliverEmailCommandHandler(_store, new SafeTemplateRenderer(), _transport).Handle(new DeliverEmailCommand(request), default);

    /// <summary>The request is refused before anything is claimed or sent.</summary>
    private async Task Refused(EmailDeliveryRequest request, string code)
    {
        Assert.Equal(code, (await Deliver(request)).Code);
        Assert.Empty(_store.Claims);
        Assert.Empty(_transport.Sent);
    }

    [Fact]
    public async Task SendsRenderedEmail()
    {
        var result = await Deliver(TestData.Delivery());

        Assert.Equal((DeliveryStatus.SENT, "SMTP_ACCEPTED"), (result.Status, result.Code));
        var sent = Assert.Single(_transport.Sent);
        Assert.Contains("href=\"https://app.bizconnect.vn/reset?code=123456\"", sent.HtmlBody);
        Assert.Contains("123456", sent.HtmlBody);
        Assert.Single(_store.Completions);
    }

    [Fact]
    public async Task VariablesAreHtmlEncoded()
    {
        await Deliver(TestData.Delivery(new("displayName", "<b>An</b>"), new("code", "123456"), new("actionUrl", "https://app.bizconnect.vn/reset"), new("expiresAt", "10:00")));

        Assert.Contains("&lt;b&gt;An&lt;/b&gt;", Assert.Single(_transport.Sent).HtmlBody);
    }

    [Fact]
    public async Task RepeatedRequestIsNotSentTwice()
    {
        var request = TestData.Delivery();
        var earlier = new EmailDeliveryResult(request.RequestId, Guid.NewGuid(), DeliveryStatus.SENT, "SMTP_ACCEPTED");
        _store.Done[request.RequestId] = earlier;

        Assert.Equal(earlier, await Deliver(request));
        Assert.Empty(_transport.Sent);
    }

    [Fact]
    public Task UnsupportedTemplateIsRefused() => Refused(TestData.Delivery() with { TemplateCode = "UNKNOWN" }, "EMAIL_TEMPLATE_NOT_SUPPORTED");

    [Fact]
    public Task NoActiveSenderIsRefused()
    {
        _store.Active = null;
        return Refused(TestData.Delivery(), "EMAIL_CONFIGURATION_NOT_ACTIVE");
    }

    [Fact]
    public Task PlainHttpLinkIsRefused() =>
        Refused(TestData.Delivery(new("actionUrl", "http://app.bizconnect.vn/reset"), new("expiresAt", "10:00")), "EMAIL_TEMPLATE_VARIABLE_INVALID");
}
