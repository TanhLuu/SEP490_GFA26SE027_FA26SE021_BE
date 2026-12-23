using System.Net.Sockets;
using System.Security.Cryptography;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Domain.Enums;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace BizConnect.Notification.Infrastructure.External;

public sealed class MailKitEmailTransport(ICredentialCipher cipher, ISmtpSessionFactory sessions) : IEmailTransport
{
    public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct) => Execute(configuration, null, ct);
    public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct) => Execute(configuration, message, ct);
    public static SecureSocketOptions Security(SmtpSecurityMode mode) => mode switch
    {
        SmtpSecurityMode.STARTTLS => SecureSocketOptions.StartTls, // Required upgrade, never opportunistic fallback.
        SmtpSecurityMode.SSL_TLS => SecureSocketOptions.SslOnConnect,
        SmtpSecurityMode.NONE => SecureSocketOptions.None, // Explicit operator choice: unencrypted SMTP.
        _ => throw new ArgumentException("Unsupported SMTP security mode.")
    };
    private async Task<EmailTransportResult> Execute(EmailConnection config, TransientEmail? email, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        ISmtpSession? session = null;
        var stage = "connect";
        try
        {
            var message = email is null ? null : Message(config, email);
            session = sessions.Create();
            await session.ConnectAsync(config.Host, config.Port, Security(config.SecurityMode), deadline.Token);
            if (config.AuthType != EmailAuthType.NONE)
            {
                stage = "credential";
                if (config.CredentialCiphertext is null || config.CredentialKeyVersion is null || string.IsNullOrWhiteSpace(config.Username))
                    return new(TransportCategory.CredentialInvalid);
                // Decrypt only here, immediately before auth. No plaintext cache; .NET/library strings cannot be reliably zeroed.
                // References are confined to this auth call and the operation-scoped disposable client, never logs or persistence.
                var secret = cipher.Unprotect(config.CredentialCiphertext, config.CredentialKeyVersion, config.ConfigurationId);
                try { stage = "authenticate"; await session.AuthenticateAsync(config.Username, secret, config.AuthType, deadline.Token); }
                finally { secret = ""; }
            }
            if (message is not null) { stage = "send"; await session.SendAsync(message, deadline.Token); }
            return new(TransportCategory.Success);
        }
        catch (OperationCanceledException) { return new(ct.IsCancellationRequested ? TransportCategory.Cancelled : TransportCategory.Timeout); }
        catch (Exception error) { return new(Classify(error, stage)); }
        finally
        {
            if (session is not null)
            {
                // QUIT failure must not turn an already accepted message into a resendable failure. Disposal always closes it.
                try { using var close = new CancellationTokenSource(TimeSpan.FromSeconds(2)); await session.DisconnectAsync(close.Token); }
                catch { }
                try { session.Dispose(); } catch { }
            }
        }
    }
    public static MimeMessage Message(EmailConnection config, TransientEmail email)
    {
        if (!DeliveryPolicy.ValidAddress(email.RecipientEmail) || !DeliveryPolicy.ValidAddress(config.FromEmail) ||
            config.ReplyToEmail is not null && !DeliveryPolicy.ValidAddress(config.ReplyToEmail) ||
            new[] { config.FromDisplayName, email.RecipientDisplayName, email.Subject }.Any(value => value?.Any(char.IsControl) == true))
            throw new ArgumentException("Invalid email headers.");
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(config.FromDisplayName, config.FromEmail));
        message.To.Add(new MailboxAddress(email.RecipientDisplayName ?? "", email.RecipientEmail));
        if (config.ReplyToEmail is not null) message.ReplyTo.Add(new MailboxAddress("", config.ReplyToEmail));
        message.Subject = email.Subject;
        message.Body = new TextPart("html") { Text = email.HtmlBody };
        return message;
    }
    public static TransportCategory Classify(Exception error, string stage) => error switch
    {
        AdminFault { Code: "CREDENTIAL_ENCRYPTION_UNAVAILABLE" } => TransportCategory.EncryptionUnavailable,
        CryptographicException => TransportCategory.CredentialInvalid,
        SslHandshakeException or System.Security.Authentication.AuthenticationException => TransportCategory.TlsFailed,
        MailKit.Security.AuthenticationException or MailKit.ServiceNotAuthenticatedException => TransportCategory.AuthenticationFailed,
        TimeoutException => TransportCategory.Timeout,
        SocketException or IOException => TransportCategory.ConnectionFailed,
        NotSupportedException when stage == "connect" => TransportCategory.TlsFailed,
        SmtpCommandException when stage == "authenticate" => TransportCategory.AuthenticationFailed,
        // 5xx: the server refuses this address or message for good. 4xx ("try again later") stays a provider error.
        SmtpCommandException { StatusCode: >= (SmtpStatusCode)500 } when stage == "send" => TransportCategory.Rejected,
        _ => TransportCategory.ProviderError
    };
}
