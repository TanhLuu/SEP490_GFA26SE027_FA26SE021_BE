using System.Net;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class DeliveryPolicyTests
{
    [Fact]
    public void Administrator_welcome_requires_password_and_login_link_without_persisting_secret_in_diagnostics()
    {
        const string password = "Aa1!<welcome-secret>";
        var request = new EmailDeliveryRequest(Guid.NewGuid(), "ASSOCIATION_ADMIN_WELCOME",  Guid.NewGuid(),
            "admin@example.test", "Administrator", [new("displayName", "Administrator"), new("temporaryPassword", password), new("actionUrl", "https://app.example.test/login")]);
        DeliveryPolicy.ValidateRequest(request);
        var template = new ActiveEmailTemplate(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "ASSOCIATION_ADMIN_WELCOME_EMAIL",
            "Association account", "<p>{{displayName}} {{temporaryPassword}}</p><a href=\"{{actionUrl}}\">Sign in</a>");
        var rendered = Renderer.Render(template, request);
        Assert.Contains("&lt;welcome-secret&gt;", rendered.HtmlBody);
        Assert.DoesNotContain(password, request.ToString());
        Assert.DoesNotContain(password, rendered.ToString());
        Assert.Equal("ASSOCIATION_ADMIN_WELCOME_EMAIL", DeliveryPolicy.PersistedCode(request.TemplateCode));
        Assert.Throws<AdminFault>(() => DeliveryPolicy.ValidateRequest(request with { TemplateVariables = request.TemplateVariables.Where(v => v.Name != "temporaryPassword").ToArray() }));
        Assert.Throws<AdminFault>(() => DeliveryPolicy.ValidateRequest(request with { TemplateVariables = request.TemplateVariables.Where(v => v.Name != "actionUrl").ToArray() }));
    }
    private static readonly SafeTemplateRenderer Renderer = new();
    private static EmailDeliveryRequest Request() => new(Guid.NewGuid(), "ASSOCIATION_STAFF_WELCOME",  Guid.NewGuid(),
        "recipient@example.test", "Recipient", [new("displayName", "<script>alert(1)</script>"), new("inviterDisplayName", "<img src=x onerror=alert(1)>"),
        new("roleName", "<b>Staff</b>"), new("actionUrl", "https://app.example.test/action?token=transient&kind=welcome"), new("temporaryPassword", "2030-01-01T00:00:00Z")]);
    private static ActiveEmailTemplate Template() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "ASSOCIATION_STAFF_WELCOME_EMAIL",
        "Account for {{displayName}}", "<p>{{displayName}} {{inviterDisplayName}} {{roleName}}</p><a href=\"{{actionUrl}}\">Sign in</a> {{temporaryPassword}}");
    [Fact]
    public void Rendering_encodes_untrusted_text_and_url_attributes_and_rejects_unsafe_or_incomplete_templates()
    {
        var request = Request(); var rendered = Renderer.Render(Template(), request);
        Assert.StartsWith("<p>", rendered.HtmlBody); Assert.DoesNotContain("<script>", rendered.HtmlBody);
        Assert.DoesNotContain("<img src=x", rendered.HtmlBody); Assert.DoesNotContain("<b>Staff</b>", rendered.HtmlBody);
        Assert.Contains(request.TemplateVariables.Single(v=>v.Name=="actionUrl").Value!, WebUtility.HtmlDecode(rendered.HtmlBody));
        Assert.Contains("&amp;", rendered.HtmlBody); Assert.DoesNotContain("{{", rendered.HtmlBody);
        Assert.DoesNotContain("transient", rendered.ToString()); Assert.DoesNotContain("transient", request.ToString());
        foreach (var variables in new IReadOnlyList<EmailVariable>[] {
            request.TemplateVariables.Where(v=>v.Name!="actionUrl").ToArray(),
            request.TemplateVariables.Append(new("unknown","x")).ToArray(), request.TemplateVariables.Append(new("roleName","duplicate")).ToArray(),
            request.TemplateVariables.Select(v=>v.Name=="actionUrl"?v with{Value="javascript:alert(1)"}:v).ToArray(),
            request.TemplateVariables.Select(v=>v.Name=="actionUrl"?v with{Value="https://app.example.test/%0d%0aInjected"}:v).ToArray(),
            request.TemplateVariables.Select(v=>v.Name=="displayName"?v with{Value="{{actionUrl}}"}:v).ToArray(),
            request.TemplateVariables.Select(v=>v.Name=="temporaryPassword"?v with{Value=null}:v).ToArray() })
            Assert.Throws<AdminFault>(()=>Renderer.Render(Template(), request with{TemplateVariables=variables}));
        foreach (var body in new[]{"<script>{{displayName}}</script>","<p onclick=\"{{displayName}}\">x</p>",
            "<img alt=\"{{displayName}}\">", "<a href={{actionUrl}}>x</a>", "<a href=\"prefix{{actionUrl}}\">x</a>", "{{object.Method()}}"})
            Assert.Throws<AdminFault>(()=>Renderer.Render(Template() with{Body=body+" {{inviterDisplayName}} {{actionUrl}} {{temporaryPassword}}"},request));
        Assert.Throws<AdminFault>(()=>Renderer.Render(Template() with{Subject="{{actionUrl}}"},request));
        var oversized = request with { TemplateVariables = request.TemplateVariables.Select(v => v.Name == "actionUrl"
            ? v with { Value = "https://app.example.test/action?token=" + new string('x', 3900) } : v).ToArray() };
        Assert.Throws<AdminFault>(() => Renderer.Render(Template() with { Body = string.Concat(Enumerable.Repeat("{{actionUrl}}", 100)) + " {{inviterDisplayName}} {{temporaryPassword}}" }, oversized));
    }
    [Fact]
    public void Internal_request_only_accepts_supported_templates_logical_identity_and_safe_address_headers()
    {
        var request=Request(); DeliveryPolicy.ValidateRequest(request);
        foreach(var code in new[]{"EMAIL_VERIFICATION","PASSWORD_RESET","ASSOCIATION_STAFF_WELCOME"}) Assert.EndsWith("_EMAIL",DeliveryPolicy.PersistedCode(code));
        foreach(var bad in new[]{request with{TemplateCode="DEMO_NOTICE"},request with{TemplateCode="BUSINESS_STAFF_INVITATION"},
            request with{RequestId=Guid.Empty},request with{RecipientAccountId=Guid.Empty},request with{RecipientAccountId=null},
            request with{RecipientEmail="invalid"},request with{RecipientEmail="recipient@example.test\r\nBcc: other@example.test"},
            request with{RecipientDisplayName="Name\nInjected"},request with{RecipientDisplayName=new string('x',257)},request with{TemplateVariables=null!}})
            Assert.Throws<AdminFault>(()=>DeliveryPolicy.ValidateRequest(bad));
        foreach(var value in new[]{"https://user:secret@app.example.test/action", "http://app.example.test/action", new string('x',4097)})
            Assert.Throws<AdminFault>(()=>Renderer.Render(Template(),request with{TemplateVariables=request.TemplateVariables.Select(v=>v.Name=="actionUrl"?v with{Value=value}:v).ToArray()}));
        Assert.Throws<AdminFault>(()=>Renderer.Render(Template(),request with{TemplateVariables=request.TemplateVariables.Select(v=>v.Name=="displayName"?v with{Value="Name\r\nInjected"}:v).ToArray()}));
    }
    [Fact]
    public void Transport_result_codes_are_bounded_and_success_does_not_mean_recipient_delivery()
    {
        foreach(var category in Enum.GetValues<TransportCategory>())
        {
            var result=new EmailTransportResult(category); Assert.Matches("^[A-Z_]+$",result.Code);
            Assert.Equal(category==TransportCategory.Success,result.Success);
        }
        Assert.Equal("SMTP_PROVIDER_ERROR",new EmailTransportResult((TransportCategory)999).Code);
        Assert.False(new EmailTransportResult(TransportCategory.AuthenticationFailed).Success);
    }
    [Fact]
    public void Development_loopback_urls_require_explicit_renderer_opt_in_and_never_allow_remote_http()
    {
        var request = Request();
        EmailDeliveryRequest WithUrl(string url) => request with { TemplateVariables = request.TemplateVariables.Select(v => v.Name == "actionUrl" ? v with { Value = url } : v).ToArray() };
        var local = WithUrl("http://localhost:5173/login?token=transient");
        Assert.Throws<AdminFault>(() => Renderer.Render(Template(), local));
        var development = new SafeTemplateRenderer(true);
        development.ValidateRequest(local);
        Assert.Contains("http://localhost:5173/", development.Render(Template(), local).HtmlBody);
        Assert.Throws<AdminFault>(() => development.ValidateRequest(WithUrl("http://web.example.test/action?token=x")));
    }
    [Fact]
    public void Membership_invitation_requires_existing_owner_and_company_context_and_escapes_content()
    {
        var request = new EmailDeliveryRequest(Guid.NewGuid(), "MEMBERSHIP_INVITATION",  Guid.NewGuid(),
            "owner@example.test", "Owner", [new("displayName", "Owner"), new("companyName", "<script>company</script>"),
            new("actionUrl", "https://app.example.test/business/membership-invitations")]);
        DeliveryPolicy.ValidateRequest(request);
        var template = new ActiveEmailTemplate(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MEMBERSHIP_INVITATION_EMAIL",
            "Membership invitation", "<p>{{displayName}} {{companyName}}</p><a href=\"{{actionUrl}}\">Review</a>");
        var rendered = Renderer.Render(template, request);
        Assert.DoesNotContain("<script>", rendered.HtmlBody); Assert.Contains("&lt;script&gt;", rendered.HtmlBody);
        Assert.Throws<AdminFault>(() => DeliveryPolicy.ValidateRequest(request with { RecipientAccountId = null }));
        Assert.Throws<AdminFault>(() => DeliveryPolicy.ValidateRequest(request with { TemplateVariables = request.TemplateVariables.Where(x => x.Name != "companyName").ToArray() }));
        Assert.Equal("MEMBERSHIP_INVITATION_EMAIL", DeliveryPolicy.PersistedCode(request.TemplateCode));
    }

}
