using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.EmailDelivery;
using MailKit.Security;
using MimeKit;

namespace BizConnect.Notification.IntegrationTests;

internal sealed class ControlledSmtpSessions : ISmtpSessionFactory
{
    public List<Session> Created { get; } = [];
    public Action<Session>? OnConnect { get; set; }
    public Exception? Failure { get; set; }
    public string FailureStage { get; set; } = "send";
    public Exception? DisconnectFailure { get; set; }
    public ISmtpSession Create() { var session=new Session(this); lock(Created){Created.Add(session);} return session; }
    public sealed class Session(ControlledSmtpSessions owner) : ISmtpSession
    {
        public string? Host { get; private set; }
        public int Port { get; private set; }
        public SecureSocketOptions Security { get; private set; }
        public string? Username { get; private set; }
        public string? AuthenticatedCredential { get; private set; }
        public EmailAuthType? AuthenticationMode { get; private set; }
        public MimeMessage? Message { get; private set; }
        public bool Disconnected { get; private set; }
        public bool Disposed { get; private set; }
        public bool Cancellable { get; private set; }
        public Task ConnectAsync(string host,int port,SecureSocketOptions security,CancellationToken ct)
        {
            Cancellable=ct.CanBeCanceled;ct.ThrowIfCancellationRequested(); Host=host;Port=port;Security=security;
            owner.OnConnect?.Invoke(this); Fail("connect");return Task.CompletedTask;
        }
        public Task AuthenticateAsync(string username,string credential,EmailAuthType mode,CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); Username=username; AuthenticatedCredential=credential;AuthenticationMode=mode;Fail("authenticate");return Task.CompletedTask; }
        public Task SendAsync(MimeMessage message,CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); Fail("send");Message=message;return Task.CompletedTask; }
        public Task DisconnectAsync(CancellationToken ct)
        { Disconnected=true; if(owner.DisconnectFailure is not null)throw owner.DisconnectFailure;return Task.CompletedTask; }
        public void Dispose()=>Disposed=true;
        private void Fail(string stage){if(owner.Failure is not null && owner.FailureStage==stage)throw owner.Failure;}
    }
}
