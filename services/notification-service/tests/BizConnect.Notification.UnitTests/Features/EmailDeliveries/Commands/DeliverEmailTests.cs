using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailDeliveries.Commands;

// FN-056-03 Deliver a platform e-mail (verification, password reset, welcome, invitation, renewal reminder)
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

    [Fact, UnitCase("FN-056-03", "UTCID01", "N", Pre = "Active sender and active password-reset template", Input = "password reset request",
        Return = "SENT / SMTP_ACCEPTED; the link is in the e-mail; attempt completed")]
    public async Task FN056_03_UTCID01_SendsRenderedEmail()
    {
        var result = await Deliver(TestData.Delivery());

        Assert.Equal((DeliveryStatus.SENT, "SMTP_ACCEPTED"), (result.Status, result.Code));
        Assert.Contains("href=\"https://app.bizconnect.vn/reset?token=abc\"", Assert.Single(_transport.Sent).HtmlBody);
        Assert.Single(_store.Completions);
    }

    [Fact, UnitCase("FN-056-03", "UTCID02", "N", Pre = "Recipient display name contains HTML", Input = "displayName '<b>An</b>'",
        Return = "Name HTML-encoded in the body; markup not injected")]
    public async Task FN056_03_UTCID02_VariablesAreHtmlEncoded()
    {
        await Deliver(TestData.Delivery(new("displayName", "<b>An</b>"), new("actionUrl", "https://app.bizconnect.vn/reset"), new("expiresAt", "10:00")));

        Assert.Contains("&lt;b&gt;An&lt;/b&gt;", Assert.Single(_transport.Sent).HtmlBody);
    }

    [Fact, UnitCase("FN-056-03", "UTCID03", "N", Pre = "The same request id was already delivered", Input = "same request again",
        Return = "Earlier result returned; e-mail not sent twice")]
    public async Task FN056_03_UTCID03_RepeatedRequestIsNotSentTwice()
    {
        var request = TestData.Delivery();
        var earlier = new EmailDeliveryResult(request.RequestId, Guid.NewGuid(), DeliveryStatus.SENT, "SMTP_ACCEPTED");
        _store.Done[request.RequestId] = earlier;

        Assert.Equal(earlier, await Deliver(request));
        Assert.Empty(_transport.Sent);
    }

    [Fact, UnitCase("FN-056-03", "UTCID04", "A", Pre = "None", Input = "template code UNKNOWN", Return = "Refused before claiming",
        Exception = "Result code EMAIL_TEMPLATE_NOT_SUPPORTED")]
    public Task FN056_03_UTCID04_UnsupportedTemplateIsRefused() => Refused(TestData.Delivery() with { TemplateCode = "UNKNOWN" }, "EMAIL_TEMPLATE_NOT_SUPPORTED");

    [Fact, UnitCase("FN-056-03", "UTCID05", "A", Pre = "No active SMTP configuration", Input = "password reset request",
        Return = "Refused before claiming", Exception = "Result code EMAIL_CONFIGURATION_NOT_ACTIVE")]
    public Task FN056_03_UTCID05_NoActiveSenderIsRefused()
    {
        _store.Active = null;
        return Refused(TestData.Delivery(), "EMAIL_CONFIGURATION_NOT_ACTIVE");
    }

    [Fact, UnitCase("FN-056-03", "UTCID06", "A", Pre = "None", Input = "actionUrl using http:// instead of https://", Return = "Refused before claiming",
        Exception = "Result code EMAIL_TEMPLATE_VARIABLE_INVALID")]
    public Task FN056_03_UTCID06_PlainHttpLinkIsRefused() =>
        Refused(TestData.Delivery(new("actionUrl", "http://app.bizconnect.vn/reset"), new("expiresAt", "10:00")), "EMAIL_TEMPLATE_VARIABLE_INVALID");

    [Fact, UnitCase("FN-056-03", "UTCID07", "A", Pre = "SMTP server rejects the login", Input = "password reset request",
        Return = "FAILED / SMTP_AUTHENTICATION_FAILED; failure recorded on the attempt")]
    public async Task FN056_03_UTCID07_RejectedLoginIsRecordedAsFailed()
    {
        _transport.Result = TransportCategory.AuthenticationFailed;

        var result = await Deliver(TestData.Delivery());

        Assert.Equal((DeliveryStatus.FAILED, "SMTP_AUTHENTICATION_FAILED"), (result.Status, result.Code));
        Assert.Single(_store.Completions);
    }
}
