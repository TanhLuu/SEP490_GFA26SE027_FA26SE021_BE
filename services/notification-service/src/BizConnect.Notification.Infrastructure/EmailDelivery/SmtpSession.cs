using BizConnect.Notification.Domain.Enums;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace BizConnect.Notification.Infrastructure.EmailDelivery;

// Small Infrastructure-only seam so the real adapter can be verified without sockets or Internet.
public interface ISmtpSession : IDisposable
{
    Task ConnectAsync(string host, int port, SecureSocketOptions security, CancellationToken ct);
    Task AuthenticateAsync(string username, string credential, EmailAuthType mode, CancellationToken ct);
    Task SendAsync(MimeMessage message, CancellationToken ct);
    Task DisconnectAsync(CancellationToken ct);
}
public interface ISmtpSessionFactory { ISmtpSession Create(); }
public sealed class MailKitSessionFactory : ISmtpSessionFactory
{
    public ISmtpSession Create() => new MailKitSession();
    private sealed class MailKitSession : ISmtpSession
    {
        // No protocol logger and no certificate-validation callback. MailKit retains certificate/hostname validation.
        private readonly SmtpClient client = new() { Timeout = 30000 };
        public Task ConnectAsync(string host, int port, SecureSocketOptions security, CancellationToken ct) => client.ConnectAsync(host, port, security, ct);
        public Task AuthenticateAsync(string username, string credential, EmailAuthType mode, CancellationToken ct) => mode switch
        {
            EmailAuthType.USER_PASSWORD or EmailAuthType.APP_PASSWORD => client.AuthenticateAsync(username, credential, ct),
            // OAUTH2 already exists in the persisted model: supplied access credential only, no OAuth acquisition/refresh engine.
            EmailAuthType.OAUTH2 => client.AuthenticateAsync(new SaslMechanismOAuth2(username, credential), ct),
            _ => throw new InvalidOperationException("Unsupported SMTP authentication mode.")
        };
        public async Task SendAsync(MimeMessage message, CancellationToken ct) { await client.SendAsync(message, ct); }
        public Task DisconnectAsync(CancellationToken ct) => client.IsConnected ? client.DisconnectAsync(true, ct) : Task.CompletedTask;
        public void Dispose() => client.Dispose();
    }
}
