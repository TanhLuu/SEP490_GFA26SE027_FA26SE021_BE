using System.Net;
using System.Security.Cryptography;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.EmailDelivery;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class EmailDeliveryPersistenceTests
{
    internal static async Task<(EmailConfigurationView Configuration,Guid TemplateId,Guid VersionId)> Prepare(PostgresFixture fixture,ICredentialCipher cipher,string secret)
    {
        await Seed(fixture);await using var db=fixture.Context();
        var provider=await db.NotificationProviders.SingleAsync(p=>p.ProviderCode=="SMTP");
        var saved=await Run(fixture,cipher,s=>s.SaveConfiguration(new(provider.NotificationProviderId,null,"mail.example.test",2525,
            SmtpSecurityMode.STARTTLS,EmailAuthType.USER_PASSWORD,"mailer@example.test",secret,"sender@example.test","Persisted sender","reply@example.test"),Actor,default));
        var active=await Run(fixture,cipher,s=>s.SetConfigurationActive(new(saved.Version),Actor,true,default));
        var template=await db.NotificationTemplates.SingleAsync(t=>t.Code=="EMAIL_VERIFICATION_EMAIL");
        var version=await Run(fixture,cipher,s=>s.CreateTemplateVersion(template.NotificationTemplateId,new("vi-VN","Security notice {{displayName}}",
            "<p>{{displayName}}</p><a href=\"{{actionUrl}}\">Continue</a><span>{{expiresAt}}</span>"),default));
        await Run(fixture,cipher,s=>s.SetTemplateVersionActive(template.NotificationTemplateId,version.TemplateVersionId,new(null),default));
        return(active,template.NotificationTemplateId,version.TemplateVersionId);
    }
    private static EmailDeliveryRequest Request(string marker)=>new(Guid.NewGuid(),"EMAIL_VERIFICATION","vi-VN",Guid.NewGuid(),
        "recipient+"+Guid.NewGuid().ToString("N")+"@example.test","Recipient",[new("displayName","<script>untrusted-display</script>"),
            new("actionUrl","https://app.example.test/verify?token="+marker+"&purpose=verification"),new("expiresAt","2030-01-01T00:00:00Z")],Guid.NewGuid());
    private static async Task<EmailDeliveryResult> Deliver(PostgresFixture fixture,ICredentialCipher cipher,ControlledSmtpSessions sessions,EmailDeliveryRequest request)
    {
        await using var db=fixture.Context();
        var service=new EmailDeliveryService(new PostgresEmailDeliveryStore(db,TimeProvider.System),new SafeTemplateRenderer(),new MailKitEmailTransport(cipher,sessions));
        return await service.DeliverEmailAsync(request);
    }
    internal static async Task AssertNotInDatabase(PostgresFixture fixture,params string[] secrets)
    {
        await using var db=fixture.Context();
        var columns=await db.Database.SqlQueryRaw<string>("SELECT table_name||'.'||column_name AS \"Value\" FROM information_schema.columns WHERE table_schema=current_schema() AND data_type IN ('text','character varying','json','jsonb')").ToArrayAsync();
        foreach(var column in columns)
        {
            var names=column.Split('.');var sql=$"SELECT EXISTS(SELECT 1 FROM \"{names[0]}\" WHERE position($1 in \"{names[1]}\"::text)>0)";
            foreach(var value in secrets)Assert.Equal(false,await fixture.SqlAsync(sql,value));
        }
        foreach(var value in secrets)Assert.Equal(false,await fixture.SqlAsync("SELECT EXISTS(SELECT 1 FROM email_configuration WHERE position(convert_to($1,'UTF8') in credential_ciphertext)>0)",value));
    }
    [Fact,Trait("Suite","Infrastructure")]
    public async Task Delivery_keeps_security_content_transient_records_safe_metadata_and_uses_runtime_updates_without_duplicate_sends()
    {
        await using var fixture=new PostgresFixture();await fixture.InitializeAsync();
        var cipher=new CredentialCipher(new Keys());var credential="smtp-marker-"+Guid.NewGuid().ToString("N");
        var prepared=await Prepare(fixture,cipher,credential);var token="action-marker-"+Guid.NewGuid().ToString("N");var request=Request(token);
        var sessions=new ControlledSmtpSessions();
        var results=await Task.WhenAll(Deliver(fixture,cipher,sessions,request),Deliver(fixture,cipher,sessions,request));
        Assert.Contains(results,r=>r.Accepted);Assert.Single(sessions.Created);
        var session=Assert.Single(sessions.Created);Assert.Equal(credential,session.AuthenticatedCredential);
        Assert.Equal("mail.example.test",session.Host);Assert.Equal(2525,session.Port);Assert.Equal("Persisted sender",session.Message!.From.Mailboxes.Single().Name);
        Assert.Equal("reply@example.test",session.Message.ReplyTo.Mailboxes.Single().Address);
        Assert.Contains(token,WebUtility.HtmlDecode(session.Message.HtmlBody));Assert.DoesNotContain("<script>",session.Message.HtmlBody);
        var duplicate=await Deliver(fixture,cipher,sessions,request);Assert.True(duplicate.Accepted);Assert.Single(sessions.Created);
        var mismatch=await Deliver(fixture,cipher,sessions,request with{RecipientAccountId=Guid.NewGuid()});Assert.Equal("EMAIL_REQUEST_CONFLICT",mismatch.Code);
        await using var inspect=fixture.Context();var notification=await inspect.Notifications.AsNoTracking().SingleAsync();
        Assert.Null(notification.Body);Assert.Null(notification.Title);Assert.Equal(request.RequestId,notification.SourceEventId);Assert.Equal(prepared.VersionId,notification.SourceObjectId);
        var attempt=await inspect.DeliveryAttempts.AsNoTracking().SingleAsync();Assert.Equal(GlobalSmtp.ProviderId,attempt.NotificationProviderId);Assert.Equal(DeliveryStatus.SENT,attempt.Status);Assert.Equal(1,attempt.AttemptNo);
        Assert.Null(attempt.ProviderMessageId);Assert.Null(attempt.ErrorCode);Assert.Null(attempt.DeliveredAt);
        Assert.Empty(await inspect.InboxMessages.ToListAsync());Assert.Empty(await inspect.OutboxMessages.ToListAsync());
        await AssertNotInDatabase(fixture,token,request.TemplateVariables.Single(v=>v.Name=="actionUrl").Value!,session.Message.HtmlBody!,session.Message.Subject!,credential,request.RecipientEmail);
        var saved=await Run(fixture,cipher,s=>s.SaveConfiguration(new(prepared.Configuration.NotificationProviderId,prepared.Configuration.Version,
            "new-mail.example.test",2626,SmtpSecurityMode.SSL_TLS,EmailAuthType.USER_PASSWORD,"mailer@example.test",null,
            "new-sender@example.test","New sender","new-reply@example.test"),Actor,default));
        var newVersion=await Run(fixture,cipher,s=>s.CreateTemplateVersion(prepared.TemplateId,new("vi-VN","New persisted subject",
            "<p>New template {{displayName}}</p><a href=\"{{actionUrl}}\">Continue</a>{{expiresAt}}"),default));
        await Run(fixture,cipher,s=>s.SetTemplateVersionActive(prepared.TemplateId,newVersion.TemplateVersionId,new(prepared.VersionId),default));
        await Seed(fixture);
        var next=Request("next-action-"+Guid.NewGuid().ToString("N"));Assert.True((await Deliver(fixture,cipher,sessions,next)).Accepted);
        var second=sessions.Created.Last();Assert.Equal(saved.SmtpHost,second.Host);Assert.Equal(saved.SmtpPort,second.Port);
        Assert.Equal(MailKit.Security.SecureSocketOptions.SslOnConnect,second.Security);Assert.Equal("New sender",second.Message!.From.Mailboxes.Single().Name);
        Assert.Equal("new-sender@example.test",second.Message.From.Mailboxes.Single().Address);Assert.Equal("New persisted subject",second.Message.Subject);Assert.Contains("New template",second.Message.HtmlBody);
        Assert.Equal(credential,second.AuthenticatedCredential);Assert.Equal(2,await inspect.DeliveryAttempts.CountAsync());
        await AssertNotInDatabase(fixture,next.TemplateVariables.Single(v=>v.Name=="actionUrl").Value!,second.Message.HtmlBody!,credential);
        foreach(var logicalCode in new[]{"PASSWORD_RESET","ASSOCIATION_STAFF_INVITATION"})
        {
            var persistedCode=DeliveryPolicy.PersistedCode(logicalCode);
            var securityTemplate=await inspect.NotificationTemplates.SingleAsync(t=>t.Code==persistedCode);
            var securityVersion=await inspect.NotificationTemplateVersions.SingleAsync(v=>v.NotificationTemplateId==securityTemplate.NotificationTemplateId && v.VersionNo==1);
            await Run(fixture,cipher,s=>s.SetTemplateVersionActive(securityTemplate.NotificationTemplateId,securityVersion.TemplateVersionId,new(null),default));
            var securityRequest=Request("other-action-"+Guid.NewGuid().ToString("N")) with{TemplateCode=logicalCode};
            if(logicalCode=="ASSOCIATION_STAFF_INVITATION")securityRequest=securityRequest with{TemplateVariables=securityRequest.TemplateVariables.Append(new EmailVariable("associationName","<img src=x onerror=alert(1)>")).ToArray()};
            Assert.True((await Deliver(fixture,cipher,sessions,securityRequest)).Accepted);
            var securityMessage=sessions.Created.Last().Message!;
            Assert.DoesNotContain("<img src=x",securityMessage.HtmlBody);
            await AssertNotInDatabase(fixture,securityRequest.TemplateVariables.Single(v=>v.Name=="actionUrl").Value!,securityMessage.HtmlBody!,credential);
        }
        Assert.Equal(4,await inspect.DeliveryAttempts.CountAsync());
    }
    [Fact,Trait("Suite","Infrastructure")]
    public async Task Missing_inactive_or_invalid_delivery_state_fails_safely_and_failed_claims_are_not_retried_with_raw_tokens()
    {
        await using var fixture=new PostgresFixture();await fixture.InitializeAsync();await Seed(fixture);
        var cipher=new CredentialCipher(new Keys());var sessions=new ControlledSmtpSessions();var request=Request("failure-marker-"+Guid.NewGuid().ToString("N"));
        Assert.Equal("EMAIL_CONFIGURATION_NOT_ACTIVE",(await Deliver(fixture,cipher,sessions,request)).Code);Assert.Empty(sessions.Created);
        var prepared=await Prepare(fixture,cipher,"credential-marker-"+Guid.NewGuid().ToString("N"));
        await fixture.SqlAsync("UPDATE notification_provider SET status='INACTIVE' WHERE notification_provider_id=$1",prepared.Configuration.NotificationProviderId);
        Assert.Equal("EMAIL_PROVIDER_INACTIVE",(await Deliver(fixture,cipher,sessions,request)).Code);Assert.Empty(sessions.Created);
        await fixture.SqlAsync("UPDATE notification_provider SET status='ACTIVE' WHERE notification_provider_id=$1",prepared.Configuration.NotificationProviderId);
        Assert.Equal("EMAIL_TEMPLATE_VERSION_NOT_ACTIVE",(await Deliver(fixture,cipher,sessions,request with{Locale="en-US"})).Code);Assert.Empty(sessions.Created);
        await fixture.SqlAsync("UPDATE notification_template SET status='INACTIVE' WHERE notification_template_id=$1",prepared.TemplateId);
        Assert.Equal("EMAIL_TEMPLATE_INACTIVE",(await Deliver(fixture,cipher,sessions,request)).Code);Assert.Empty(sessions.Created);
        await fixture.SqlAsync("UPDATE notification_template SET status='ACTIVE' WHERE notification_template_id=$1",prepared.TemplateId);
        var marker=request.TemplateVariables.Single(v=>v.Name=="actionUrl").Value!;
        sessions.Failure=new Exception("Provider reflected "+marker);var failed=await Deliver(fixture,cipher,sessions,request);
        Assert.Equal(DeliveryStatus.FAILED,failed.Status);Assert.Equal("SMTP_PROVIDER_ERROR",failed.Code);Assert.DoesNotContain(marker,failed.ToString());
        sessions.Failure=null;var duplicate=await Deliver(fixture,cipher,sessions,request);Assert.Equal(failed,duplicate);Assert.Single(sessions.Created);
        await using var db=fixture.Context();var config=await db.EmailConfigurations.AsNoTracking().SingleAsync();var tampered=config.CredentialCiphertext!.ToArray();tampered[^1]^=1;
        await fixture.SqlAsync("UPDATE email_configuration SET credential_ciphertext=$1 WHERE email_configuration_id=$2",tampered,config.EmailConfigurationId);
        var corrupt=await Deliver(fixture,cipher,sessions,Request("corrupt-marker-"+Guid.NewGuid().ToString("N")));
        Assert.Equal("SMTP_CREDENTIAL_INVALID",corrupt.Code);Assert.Null(sessions.Created.Last().AuthenticatedCredential);Assert.Null(sessions.Created.Last().Message);
        Assert.Equal(2,await db.DeliveryAttempts.CountAsync());Assert.Empty(await db.InboxMessages.ToListAsync());Assert.Empty(await db.OutboxMessages.ToListAsync());
        await AssertNotInDatabase(fixture,marker,request.TemplateVariables.Single(v=>v.Name=="actionUrl").Value!,request.RecipientEmail);
        await Seed(fixture);Assert.Equal(2,await db.DeliveryAttempts.CountAsync());
    }
}
