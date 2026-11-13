using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailDeliveries.Commands;

// FN-056-01 View, save and activate/deactivate email configuration
public sealed class DeliverEmailTests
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

    [Fact, UnitCase("FN-056-01", "UTCID05", "N", Pre = "Active sender and active password-reset template", Input = "password reset request",
        Return = "SENT / SMTP_ACCEPTED; the code and the link are in the e-mail; attempt completed")]
    public async Task FN056_01_UTCID05_SendsRenderedEmail()
    {
        var result = await Deliver(TestData.Delivery());

        Assert.Equal((DeliveryStatus.SENT, "SMTP_ACCEPTED"), (result.Status, result.Code));
        var sent = Assert.Single(_transport.Sent);
        Assert.Contains("href=\"https://app.bizconnect.vn/reset?code=123456\"", sent.HtmlBody);
        Assert.Contains("123456", sent.HtmlBody);
        Assert.Single(_store.Completions);
    }

    [Fact, UnitCase("FN-056-01", "UTCID06", "N", Pre = "Recipient display name contains HTML", Input = "displayName '<b>An</b>'",
        Return = "Name HTML-encoded in the body; markup not injected")]
    public async Task FN056_01_UTCID06_VariablesAreHtmlEncoded()
    {
        await Deliver(TestData.Delivery(new("displayName", "<b>An</b>"), new("code", "123456"), new("actionUrl", "https://app.bizconnect.vn/reset"), new("expiresAt", "10:00")));

        Assert.Contains("&lt;b&gt;An&lt;/b&gt;", Assert.Single(_transport.Sent).HtmlBody);
    }

    [Fact, UnitCase("FN-056-01", "UTCID07", "N", Pre = "The same request id was already delivered", Input = "same request again",
        Return = "Earlier result returned; e-mail not sent twice")]
    public async Task FN056_01_UTCID07_RepeatedRequestIsNotSentTwice()
    {
        var request = TestData.Delivery();
        var earlier = new EmailDeliveryResult(request.RequestId, Guid.NewGuid(), DeliveryStatus.SENT, "SMTP_ACCEPTED");
        _store.Done[request.RequestId] = earlier;

        Assert.Equal(earlier, await Deliver(request));
        Assert.Empty(_transport.Sent);
    }

    [Fact, UnitCase("FN-056-01", "UTCID12", "A", Pre = "None", Input = "template code UNKNOWN", Return = "Refused before claiming",
        Exception = "Result code EMAIL_TEMPLATE_NOT_SUPPORTED")]
    public Task FN056_01_UTCID12_UnsupportedTemplateIsRefused() => Refused(TestData.Delivery() with { TemplateCode = "UNKNOWN" }, "EMAIL_TEMPLATE_NOT_SUPPORTED");

    [Fact, UnitCase("FN-056-01", "UTCID13", "A", Pre = "No active SMTP configuration", Input = "password reset request",
        Return = "Refused before claiming", Exception = "Result code EMAIL_CONFIGURATION_NOT_ACTIVE")]
    public Task FN056_01_UTCID13_NoActiveSenderIsRefused()
    {
        _store.Active = null;
        return Refused(TestData.Delivery(), "EMAIL_CONFIGURATION_NOT_ACTIVE");
    }

    [Fact, UnitCase("FN-056-01", "UTCID14", "A", Pre = "None", Input = "actionUrl using http:// instead of https://", Return = "Refused before claiming",
        Exception = "Result code EMAIL_TEMPLATE_VARIABLE_INVALID")]
    public Task FN056_01_UTCID14_PlainHttpLinkIsRefused() =>
        Refused(TestData.Delivery(new("actionUrl", "http://app.bizconnect.vn/reset"), new("expiresAt", "10:00")), "EMAIL_TEMPLATE_VARIABLE_INVALID");

}
