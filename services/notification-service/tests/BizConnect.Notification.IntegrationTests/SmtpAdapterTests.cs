using System.Net.Sockets;
using System.Security.Cryptography;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.EmailDelivery;
using MailKit.Security;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class SmtpAdapterTests
{
    [Fact,Trait("Suite","Infrastructure")]
    public async Task Production_adapter_maps_persisted_modes_headers_authentication_and_sanitized_failures_without_network()
    {
        var cipher=new SpyCipher(new CredentialCipher(new Keys()));var id=Guid.NewGuid();
        var secret=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));var encrypted=cipher.Protect(secret,id);
        var config=new EmailConnection(id,Guid.NewGuid(),"mail.example.test",2525,SmtpSecurityMode.STARTTLS,EmailAuthType.USER_PASSWORD,
            "mailer@example.test",encrypted.Ciphertext,encrypted.KeyVersion,"sender@example.test","Persisted sender","reply@example.test");
        var sessions=new ControlledSmtpSessions();
        sessions.OnConnect=_=>Assert.Equal(0,cipher.Decryptions);
        var adapter=new MailKitEmailTransport(cipher,sessions);
        var verified=await adapter.VerifyAsync(config,default);Assert.True(verified.Success);
        var session=Assert.Single(sessions.Created);Assert.Equal(config.Host,session.Host);Assert.Equal(config.Port,session.Port);
        Assert.Equal(SecureSocketOptions.StartTls,session.Security);Assert.Equal(config.Username,session.Username);Assert.Equal(secret,session.AuthenticatedCredential);
        Assert.Null(session.Message);Assert.True(session.Disconnected);Assert.True(session.Disposed);Assert.True(session.Cancellable);Assert.Equal(1,cipher.Decryptions);
        sessions.OnConnect=null;
        foreach(var auth in new[]{EmailAuthType.USER_PASSWORD,EmailAuthType.APP_PASSWORD,EmailAuthType.OAUTH2,EmailAuthType.NONE})
        {
            var sent=await adapter.SendAsync(config with{AuthType=auth,CredentialCiphertext=auth==EmailAuthType.NONE?null:encrypted.Ciphertext,
                CredentialKeyVersion=auth==EmailAuthType.NONE?null:encrypted.KeyVersion,Username=auth==EmailAuthType.NONE?null:config.Username},
                new("recipient@example.test","Recipient","Persisted subject","<p>Transient content</p>"),default);
            Assert.True(sent.Success);var current=sessions.Created.Last();Assert.Equal(auth==EmailAuthType.NONE?null:auth,current.AuthenticationMode);
            Assert.Equal(config.FromEmail,current.Message!.From.Mailboxes.Single().Address);Assert.Equal(config.FromDisplayName,current.Message.From.Mailboxes.Single().Name);
            Assert.Equal(config.ReplyToEmail,current.Message.ReplyTo.Mailboxes.Single().Address);Assert.Equal("recipient@example.test",current.Message.To.Mailboxes.Single().Address);
            Assert.Equal("Persisted subject",current.Message.Subject);Assert.True(current.Disposed);
        }
        Assert.Equal(SecureSocketOptions.None,MailKitEmailTransport.Security(SmtpSecurityMode.NONE));Assert.Equal(SecureSocketOptions.SslOnConnect,MailKitEmailTransport.Security(SmtpSecurityMode.SSL_TLS));
        const string sensitive="raw-provider-secret-action-url";
        foreach(var failure in new (Exception Error,string Stage,TransportCategory Expected)[]{
            (new MailKit.Security.AuthenticationException(sensitive),"authenticate",TransportCategory.AuthenticationFailed),
            (new SocketException((int)SocketError.ConnectionRefused),"connect",TransportCategory.ConnectionFailed),
            (new System.Security.Authentication.AuthenticationException(sensitive),"connect",TransportCategory.TlsFailed),
            (new NotSupportedException(sensitive),"connect",TransportCategory.TlsFailed),
            (new TimeoutException(sensitive),"send",TransportCategory.Timeout),(new Exception(sensitive),"send",TransportCategory.ProviderError)})
        {
            sessions.Failure=failure.Error;sessions.FailureStage=failure.Stage;
            var result=await adapter.SendAsync(config,new("recipient@example.test",null,"Subject","Transient body"),default);
            Assert.Equal(failure.Expected,result.Category);Assert.DoesNotContain(sensitive,result.ToString());Assert.True(sessions.Created.Last().Disposed);
        }
        sessions.Failure=null;sessions.DisconnectFailure=new Exception(sensitive);
        Assert.True((await adapter.SendAsync(config,new("recipient@example.test",null,"Subject","Transient body"),default)).Success);
        var corrupt=encrypted.Ciphertext.ToArray();corrupt[^1]^=1;
        Assert.Equal(TransportCategory.CredentialInvalid,(await adapter.VerifyAsync(config with{CredentialCiphertext=corrupt},default)).Category);
        using var cancelled=new CancellationTokenSource();cancelled.Cancel();Assert.Equal(TransportCategory.Cancelled,(await adapter.VerifyAsync(config,cancelled.Token)).Category);
        Assert.Throws<ArgumentException>(()=>MailKitEmailTransport.Message(config,new("recipient@example.test\r\nInjected",null,"Subject","Body")));
        foreach (var newline in new[] { "\r", "\n", "\r\n" })
        {
            var email = new TransientEmail("recipient@example.test", "Recipient", "Subject", "Body");
            foreach (var invalid in new[] { config with { FromEmail = config.FromEmail + newline },
                config with { FromDisplayName = config.FromDisplayName + newline }, config with { ReplyToEmail = config.ReplyToEmail + newline } })
                Assert.Throws<ArgumentException>(() => MailKitEmailTransport.Message(invalid, email));
            Assert.Throws<ArgumentException>(() => MailKitEmailTransport.Message(config, email with { Subject = "Subject" + newline }));
        }
    }
    private sealed class SpyCipher(ICredentialCipher inner):ICredentialCipher
    {
        public int Decryptions{get;private set;}
        public ProtectedCredential Protect(string plaintext,Guid id)=>inner.Protect(plaintext,id);
        public string Unprotect(byte[] bytes,string version,Guid id){Decryptions++;return inner.Unprotect(bytes,version,id);}
    }
}
