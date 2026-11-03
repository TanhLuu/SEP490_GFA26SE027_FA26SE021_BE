using System.Security.Cryptography;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkAllNotificationsRead;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkNotificationRead;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetUnreadCount;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Domain.Rules;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests;

/// <summary>FN-055 in-app and push notifications, FN-056 email configuration, FN-057 email templates.</summary>
public sealed partial class NotificationTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
    private readonly Guid _me = Guid.NewGuid();
    private readonly Inbox _inbox = new();

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    /// <summary>Recipient rows of every account; each method only sees the caller's own rows.</summary>
    private sealed class Inbox : IInAppNotificationStore
    {
        public readonly List<(Guid Account, InAppNotificationView View)> Rows = new();
        public InAppNotificationView Add(Guid account, DateTimeOffset? readAt = null)
        {
            var view = new InAppNotificationView(Guid.NewGuid(), "EVENT_PUBLISHED", Guid.NewGuid(), "New event", "Trade night on 7 Nov", "EVENT", Guid.NewGuid(), T0.AddHours(-1), readAt);
            Rows.Add((account, view));
            return view;
        }
        private IEnumerable<InAppNotificationView> Of(Guid account) => Rows.Where(r => r.Account == account).Select(r => r.View);
        public Task<(InAppNotificationResult Result, IReadOnlyList<CreatedInAppNotification> Created)> CreateAsync(string producer, InAppNotificationRequest request, DateTimeOffset now, CancellationToken ct)
        {
            var created = request.RecipientAccountIds.Select(a => new CreatedInAppNotification(a, new InAppNotificationView(Guid.NewGuid(), request.TopicCode, request.TenantId,
                request.Title, request.Body, request.ObjectType, request.ObjectId, now, null))).ToList();
            Rows.AddRange(created.Select(c => (c.AccountId, c.View)));
            return Task.FromResult<(InAppNotificationResult, IReadOnlyList<CreatedInAppNotification>)>((new(Guid.NewGuid(), false, created.Count), created));
        }
        public Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct)
        {
            var rows = Of(accountId).Where(v => !unreadOnly || v.ReadAt is null).ToList();
            return Task.FromResult(new InAppNotificationPage(rows.Skip((page - 1) * pageSize).Take(pageSize).ToList(), page, pageSize, rows.Count, rows.Count(v => v.ReadAt is null)));
        }
        public Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct) => Task.FromResult(Of(accountId).Count(v => v.ReadAt is null));
        public Task<InAppNotificationView?> GetAsync(Guid accountId, Guid id, CancellationToken ct) => Task.FromResult(Of(accountId).FirstOrDefault(v => v.NotificationId == id));
        public Task<bool> MarkReadAsync(Guid accountId, Guid notificationId, DateTimeOffset now, CancellationToken ct)
        {
            var index = Rows.FindIndex(r => r.Account == accountId && r.View.NotificationId == notificationId);
            if (index < 0) return Task.FromResult(false);
            if (Rows[index].View.ReadAt is null) Rows[index] = (accountId, Rows[index].View with { ReadAt = now });
            return Task.FromResult(true);
        }
        public Task<int> MarkAllReadAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
        {
            var changed = 0;
            for (var i = 0; i < Rows.Count; i++)
                if (Rows[i].Account == accountId && Rows[i].View.ReadAt is null) { Rows[i] = (accountId, Rows[i].View with { ReadAt = now }); changed++; }
            return Task.FromResult(changed);
        }
    }

    private sealed class Realtime(bool fail = false) : IInAppNotificationPublisher
    {
        public int Published;
        public Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct)
        { Published += created.Count; return fail ? throw new InvalidOperationException("hub down") : Task.CompletedTask; }
    }

    /// <summary>Sends each in-app request through its MediatR handler, as the controllers and broker do.</summary>
    private sealed class InAppHandlers(IInAppNotificationStore store, IInAppNotificationPublisher publisher, TimeProvider clock)
    {
        public Task<InAppNotificationResult> CreateAsync(string producer, InAppNotificationRequest request, CancellationToken ct) =>
            new CreateInAppNotificationCommandHandler(store, publisher, clock).Handle(new(producer, request), ct);
        public Task<InAppNotificationPage> ListAsync(Guid account, bool unreadOnly, int page, int pageSize, CancellationToken ct) =>
            new ListNotificationsQueryHandler(store).Handle(new(account, unreadOnly, page, pageSize), ct);
        public Task<InAppNotificationView> GetAsync(Guid account, Guid id, CancellationToken ct) =>
            new GetNotificationQueryHandler(store).Handle(new(account, id), ct);
        public Task<int> UnreadCountAsync(Guid account, CancellationToken ct) => new GetUnreadCountQueryHandler(store).Handle(new(account), ct);
        public Task MarkReadAsync(Guid account, Guid id, CancellationToken ct) =>
            new MarkNotificationReadCommandHandler(store, clock).Handle(new(account, id), ct);
        public Task<int> MarkAllReadAsync(Guid account, CancellationToken ct) =>
            new MarkAllNotificationsReadCommandHandler(store, clock).Handle(new(account), ct);
    }

    private InAppHandlers Notifications(Realtime? realtime = null) => new(_inbox, realtime ?? new Realtime(), new FixedClock(T0));

    private static Task<EmailDeliveryResult> Deliver(IEmailDeliveryStore store, IEmailTransport smtp, EmailDeliveryRequest request) =>
        new DeliverEmailCommandHandler(store, new SafeTemplateRenderer(), smtp).Handle(new DeliverEmailCommand(request), default);
    private static async Task<string> Fault(Func<Task> action) => (await Assert.ThrowsAsync<AdminFault>(action)).Code;

    // FN-055-01 View notification list and details
    [Fact, UnitCase("FN-055-01", "UTCID01", "N", Pre = "Account has 2 unread and 1 read notifications", Input = "list page 1, size 20",
        Return = "3 items; UnreadCount = 2")]
    public async Task FN055_01_UTCID01_List()
    {
        _inbox.Add(_me); _inbox.Add(_me); _inbox.Add(_me, T0.AddMinutes(-5));
        var page = await Notifications().ListAsync(_me, false, 1, 20, default);
        Assert.Equal(3, page.Items.Count);
        Assert.Equal(2, page.UnreadCount);
    }

    [Fact, UnitCase("FN-055-01", "UTCID02", "N", Pre = "Own notification N1", Input = "open detail of N1", Return = "N1 with title 'New event'")]
    public async Task FN055_01_UTCID02_Detail()
        => Assert.Equal("New event", (await Notifications().GetAsync(_me, _inbox.Add(_me).NotificationId, default)).Title);

    [Fact, UnitCase("FN-055-01", "UTCID03", "A", Pre = "Notification N2 belongs to another account", Input = "open detail of N2",
        Return = "No data", Exception = "AdminFault 404 NOTIFICATION_NOT_FOUND")]
    public async Task FN055_01_UTCID03_OtherAccount()
        => Assert.Equal("NOTIFICATION_NOT_FOUND", await Fault(() => Notifications().GetAsync(_me, _inbox.Add(Guid.NewGuid()).NotificationId, default)));

    [Fact, UnitCase("FN-055-01", "UTCID04", "B", Pre = "Account has notifications", Input = "pageSize = 100", Return = "Page returned with PageSize 100")]
    public async Task FN055_01_UTCID04_PageSize100()
        => Assert.Equal(100, (await Notifications().ListAsync(_me, false, 1, 100, default)).PageSize);

    [Fact, UnitCase("FN-055-01", "UTCID05", "B", Pre = "Account has notifications", Input = "pageSize = 101",
        Return = "No data", Exception = "AdminFault 400 INVALID_PAGINATION")]
    public async Task FN055_01_UTCID05_PageSize101()
        => Assert.Equal("INVALID_PAGINATION", await Fault(() => Notifications().ListAsync(_me, false, 1, 101, default)));

    [Fact, UnitCase("FN-055-01", "UTCID06", "N", Pre = "Community service raises EVENT_PUBLISHED for 2 members; realtime hub is down", Input = "create in-app notification",
        Return = "2 recipients stored; publish failure ignored")]
    public async Task FN055_01_UTCID06_CreateFromProducer()
    {
        var result = await Notifications(new Realtime(fail: true)).CreateAsync("community-event-service",
            new InAppNotificationRequest(Guid.NewGuid(), InAppTopics.EventPublished, Guid.NewGuid(), "New event", "Trade night", "EVENT", Guid.NewGuid(), [_me, Guid.NewGuid()]), default);
        Assert.Equal(2, result.Recipients);
        Assert.Equal(2, _inbox.Rows.Count);
    }

    [Fact, UnitCase("FN-055-01", "UTCID07", "A", Pre = "EVENT_PUBLISHED is owned by community-event-service", Input = "b2b-networking-service raises EVENT_PUBLISHED",
        Return = "Nothing stored", Exception = "AdminFault 400 IN_APP_NOTIFICATION_INVALID")]
    public async Task FN055_01_UTCID07_WrongProducer()
    {
        Assert.Equal("IN_APP_NOTIFICATION_INVALID", await Fault(() => Notifications().CreateAsync("b2b-networking-service",
            new InAppNotificationRequest(Guid.NewGuid(), InAppTopics.EventPublished, Guid.NewGuid(), "New event", "Trade night", null, null, [_me]), default)));
        Assert.Empty(_inbox.Rows);
    }

    // FN-055-02 Mark one or all notifications as read
    [Fact, UnitCase("FN-055-02", "UTCID01", "N", Pre = "Own unread notification N1", Input = "mark N1 read at T0", Return = "N1 ReadAt = T0; unread count 0")]
    public async Task FN055_02_UTCID01_MarkOne()
    {
        var n1 = _inbox.Add(_me);
        var service = Notifications();
        await service.MarkReadAsync(_me, n1.NotificationId, default);
        Assert.Equal(T0, (await service.GetAsync(_me, n1.NotificationId, default)).ReadAt);
        Assert.Equal(0, await service.UnreadCountAsync(_me, default));
    }

    [Fact, UnitCase("FN-055-02", "UTCID02", "N", Pre = "2 own unread, 1 unread of another account", Input = "mark all read",
        Return = "2 updated; other account still has 1 unread")]
    public async Task FN055_02_UTCID02_MarkAll()
    {
        var other = Guid.NewGuid();
        _inbox.Add(_me); _inbox.Add(_me); _inbox.Add(other);
        Assert.Equal(2, await Notifications().MarkAllReadAsync(_me, default));
        Assert.Equal(1, await Notifications().UnreadCountAsync(other, default));
    }

    [Fact, UnitCase("FN-055-02", "UTCID03", "A", Pre = "Notification belongs to another account", Input = "mark it read",
        Return = "Not changed", Exception = "AdminFault 404 NOTIFICATION_NOT_FOUND")]
    public async Task FN055_02_UTCID03_OtherAccount()
    {
        var foreign = _inbox.Add(Guid.NewGuid());
        Assert.Equal("NOTIFICATION_NOT_FOUND", await Fault(() => Notifications().MarkReadAsync(_me, foreign.NotificationId, default)));
        Assert.Null(_inbox.Rows.Single().View.ReadAt);
    }

    [Fact, UnitCase("FN-055-02", "UTCID04", "B", Pre = "N1 already read at T0-5m", Input = "mark N1 read again", Return = "ReadAt stays T0-5m")]
    public async Task FN055_02_UTCID04_AlreadyRead()
    {
        var n1 = _inbox.Add(_me, T0.AddMinutes(-5));
        await Notifications().MarkReadAsync(_me, n1.NotificationId, default);
        Assert.Equal(T0.AddMinutes(-5), _inbox.Rows.Single().View.ReadAt);
    }

    [Fact, UnitCase("FN-055-02", "UTCID05", "A", Pre = "Recipient row", Input = "status UNREAD but ReadAt set",
        Return = "Row rejected", Exception = "ArgumentException")]
    public void FN055_02_UTCID05_InconsistentRow()
        => Assert.Throws<ArgumentException>(() => NotificationRules.Validate(new NotificationRecipient
        {
            NotificationRecipientId = Guid.NewGuid(), NotificationId = Guid.NewGuid(), AccountId = _me,
            InAppStatus = RecipientStatus.UNREAD, CreatedAt = T0, ReadAt = T0.AddMinutes(1)
        }));

    // FN-055-03 Enable/disable push and register/revoke Android device
    [Fact, UnitCase("FN-055-03", "UTCID01", "N", Pre = "Business owner on Android", Input = "installationId='android-install_01:abcdefghij'",
        Return = "Request accepted (no exception)")]
    public void FN055_03_UTCID01_ValidDevice()
        => Assert.Null(Record.Exception(() => MobilePushRules.Validate(_me, new RegisterPushDeviceRequest("android-install_01:abcdefghij"))));

    [Fact, UnitCase("FN-055-03", "UTCID02", "B", Pre = "Business owner on Android", Input = "installationId length 19",
        Return = "Rejected", Exception = "AdminFault 400 INVALID_PUSH_DEVICE")]
    public void FN055_03_UTCID02_Length19()
        => Assert.Equal("INVALID_PUSH_DEVICE", Assert.Throws<AdminFault>(() => MobilePushRules.Validate(_me, new RegisterPushDeviceRequest(new string('a', 19)))).Code);

    [Fact, UnitCase("FN-055-03", "UTCID03", "B", Pre = "Business owner on Android", Input = "installationId length 200", Return = "Request accepted")]
    public void FN055_03_UTCID03_Length200()
        => Assert.Null(Record.Exception(() => MobilePushRules.Validate(_me, new RegisterPushDeviceRequest(new string('a', 200)))));

    [Fact, UnitCase("FN-055-03", "UTCID04", "A", Pre = "Business owner on Android", Input = "installationId contains '/'",
        Return = "Rejected", Exception = "AdminFault 400 INVALID_PUSH_DEVICE")]
    public void FN055_03_UTCID04_BadCharacter()
        => Assert.Throws<AdminFault>(() => MobilePushRules.Validate(_me, new RegisterPushDeviceRequest("android/install/0123456789")));

    [Fact, UnitCase("FN-055-03", "UTCID05", "N", Pre = "Active Android device of the recipient, push enabled, unread notification", Input = "check eligibility",
        Return = "true")]
    public void FN055_03_UTCID05_Eligible() => Assert.True(MobilePushRules.Eligible(_me, _me, true, true, false, T0.AddDays(-1), T0));

    [Fact, UnitCase("FN-055-03", "UTCID06", "A", Pre = "Owner turned push off", Input = "check eligibility", Return = "false (no push sent)")]
    public void FN055_03_UTCID06_OptedOut() => Assert.False(MobilePushRules.Eligible(_me, _me, true, true, true, T0.AddDays(-1), T0));

    [Fact, UnitCase("FN-055-03", "UTCID07", "B", Pre = "Device last seen 90 days and 1 second ago", Input = "check eligibility", Return = "false (stale device)")]
    public void FN055_03_UTCID07_Stale() => Assert.False(MobilePushRules.Eligible(_me, _me, true, true, false, T0.AddDays(-90).AddSeconds(-1), T0));

    [Fact, UnitCase("FN-055-03", "UTCID08", "N", Pre = "Topic B2B_MESSAGE; title longer than 100 characters", Input = "build push content",
        Return = "Channel bizconnect_messages; title clipped to 100 characters")]
    public void FN055_03_UTCID08_Content()
    {
        var content = MobilePushRules.Content("B2B_MESSAGE", new string('T', 150), "Hello");
        Assert.Equal(PushChannels.Messages, content.ChannelId);
        Assert.Equal(100, content.Title.Length);
    }

    // FN-056-01 View, save and activate email configuration
    private static SaveEmailConfiguration Smtp(string host = "smtp.bizconnect.vn", int port = 587, EmailAuthType auth = EmailAuthType.APP_PASSWORD) =>
        new(null, null, host, port, SmtpSecurityMode.STARTTLS, auth, "noreply@bizconnect.vn", "app-password", "noreply@bizconnect.vn", "BizConnect", null);

    [Fact, UnitCase("FN-056-01", "UTCID01", "N", Pre = "Super admin", Input = "host smtp.bizconnect.vn; port 587; STARTTLS; APP_PASSWORD",
        Return = "Input accepted (no exception)")]
    public void FN056_01_UTCID01_Valid() => Assert.Null(Record.Exception(() => EmailConfigurationRules.RawConfiguration(Smtp())));

    [Fact, UnitCase("FN-056-01", "UTCID02", "B", Pre = "Super admin", Input = "port = 0",
        Return = "Rejected", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public void FN056_01_UTCID02_Port0()
        => Assert.Equal("EMAIL_CONFIGURATION_INVALID", Assert.Throws<AdminFault>(() => EmailConfigurationRules.RawConfiguration(Smtp(port: 0))).Code);

    [Fact, UnitCase("FN-056-01", "UTCID03", "B", Pre = "Super admin", Input = "port = 65535", Return = "Input accepted")]
    public void FN056_01_UTCID03_Port65535() => Assert.Null(Record.Exception(() => EmailConfigurationRules.RawConfiguration(Smtp(port: 65535))));

    [Fact, UnitCase("FN-056-01", "UTCID04", "A", Pre = "Super admin", Input = "host 'smtp bizconnect.vn' (space)",
        Return = "Rejected", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public void FN056_01_UTCID04_BadHost() => Assert.Throws<AdminFault>(() => EmailConfigurationRules.RawConfiguration(Smtp("smtp bizconnect.vn")));

    [Fact, UnitCase("FN-056-01", "UTCID05", "A", Pre = "Super admin", Input = "authType OAUTH2 (not supported)",
        Return = "Rejected", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public void FN056_01_UTCID05_OAuth() => Assert.Throws<AdminFault>(() => EmailConfigurationRules.RawConfiguration(Smtp(auth: EmailAuthType.OAUTH2)));

    [Fact, UnitCase("FN-056-01", "UTCID06", "A", Pre = "Saved configuration has a password", Input = "replacement password '********' (UI mask)",
        Return = "Rejected; saved password kept", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public void FN056_01_UTCID06_MaskedPassword() => Assert.Throws<AdminFault>(() => EmailConfigurationRules.Replacement("********"));

    private sealed class Keys : ICredentialKeySource
    {
        private readonly byte[] _key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        public string CurrentVersion => "k1";
        public byte[] GetKey(string version) => (byte[])_key.Clone();
    }

    [Fact, UnitCase("FN-056-01", "UTCID07", "N", Pre = "Credential key k1 configured", Input = "protect 'app-password' for configuration C1, then unprotect",
        Return = "Ciphertext differs from plaintext; unprotect returns 'app-password'")]
    public void FN056_01_UTCID07_CredentialRoundTrip()
    {
        var cipher = new CredentialCipher(new Keys());
        var configuration = Guid.NewGuid();
        var sealedValue = cipher.Protect("app-password", configuration);
        Assert.Equal("k1", sealedValue.KeyVersion);
        Assert.Equal("app-password", cipher.Unprotect(sealedValue.Ciphertext, sealedValue.KeyVersion, configuration));
    }

    [Fact, UnitCase("FN-056-01", "UTCID08", "A", Pre = "Credential sealed for configuration C1", Input = "unprotect as configuration C2",
        Return = "No password returned", Exception = "CryptographicException")]
    public void FN056_01_UTCID08_WrongConfiguration()
    {
        var cipher = new CredentialCipher(new Keys());
        var sealedValue = cipher.Protect("app-password", Guid.NewGuid());
        Assert.ThrowsAny<CryptographicException>(() => cipher.Unprotect(sealedValue.Ciphertext, sealedValue.KeyVersion, Guid.NewGuid()));
    }

    // FN-056-02 Send test email
    private sealed class DeliveryStore : IEmailDeliveryStore
    {
        public readonly Dictionary<Guid, EmailDeliveryResult> Done = new();
        public EmailTransportResult? Completed;
        public int Claims;
        public Task<EmailDeliveryResult?> FindAsync(DeliveryIdentity identity, CancellationToken ct) => Task.FromResult(Done.GetValueOrDefault(identity.RequestId));
        public Task<EmailConfiguration?> GetActiveConfigurationAsync(CancellationToken ct) => Task.FromResult<EmailConfiguration?>(new EmailConfiguration
        {
            EmailConfigurationId = Guid.NewGuid(), SmtpHost = "smtp.bizconnect.vn", SmtpPort = 587, SecurityMode = SmtpSecurityMode.STARTTLS,
            AuthType = EmailAuthType.APP_PASSWORD, Username = "noreply@bizconnect.vn", CredentialCiphertext = new byte[48], CredentialKeyVersion = "k1",
            FromEmail = "noreply@bizconnect.vn", FromDisplayName = "BizConnect", Status = CatalogStatus.ACTIVE, IsDefault = true,
            CreatedByAccountId = Guid.NewGuid(), CreatedAt = T0, UpdatedAt = T0
        });
        public Task<ActiveEmailTemplate> GetActiveTemplateAsync(string logicalCode, CancellationToken ct) => Task.FromResult(new ActiveEmailTemplate(
            "ACCOUNT", Guid.NewGuid(), Guid.NewGuid(), "PASSWORD_RESET_EMAIL", "Reset your password", "<p>Hi {{displayName}}</p><a href=\"{{actionUrl}}\">Reset</a> before {{expiresAt}}"));
        public Task<(Guid? ClaimedAttemptId, EmailDeliveryResult? Existing)> ClaimAsync(DeliveryClaim claim, CancellationToken ct)
        { Claims++; return Task.FromResult<(Guid?, EmailDeliveryResult?)>((Guid.NewGuid(), null)); }
        public Task CompleteAsync(Guid attemptId, EmailTransportResult transportResult, CancellationToken ct) { Completed = transportResult; return Task.CompletedTask; }
    }

    private sealed class Smtp_(TransportCategory outcome, bool crash = false) : IEmailTransport
    {
        public TransientEmail? Sent;
        public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct) => Task.FromResult(new EmailTransportResult(outcome));
        public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
        { Sent = message; return crash ? throw new IOException("socket closed") : Task.FromResult(new EmailTransportResult(outcome)); }
    }

    private static EmailDeliveryRequest ResetMail(string email = "owner@abc.vn", Guid? id = null, string template = "PASSWORD_RESET") =>
        new(id ?? Guid.NewGuid(), template, Guid.NewGuid(), email, "Owner <ABC>",
            [new("displayName", "Owner <ABC>"), new("actionUrl", "https://bizconnect.vn/reset?t=1"), new("expiresAt", "2026-10-31 11:00")], Guid.NewGuid());

    [Fact, UnitCase("FN-056-02", "UTCID01", "N", Pre = "Active SMTP configuration and template; SMTP accepts", Input = "send to owner@abc.vn",
        Return = "Status SENT, code SMTP_ACCEPTED; HTML variables encoded")]
    public async Task FN056_02_UTCID01_Sent()
    {
        var smtp = new Smtp_(TransportCategory.Success);
        var result = await Deliver(new DeliveryStore(), smtp, ResetMail());
        Assert.Equal(DeliveryStatus.SENT, result.Status);
        Assert.Equal("SMTP_ACCEPTED", result.Code);
        Assert.Contains("Owner &lt;ABC&gt;", smtp.Sent!.HtmlBody);
    }

    [Fact, UnitCase("FN-056-02", "UTCID02", "A", Pre = "SMTP rejects the login", Input = "send test email",
        Return = "Status FAILED, code SMTP_AUTHENTICATION_FAILED")]
    public async Task FN056_02_UTCID02_AuthFailed()
    {
        var store = new DeliveryStore();
        var result = await Deliver(store, new Smtp_(TransportCategory.AuthenticationFailed), ResetMail());
        Assert.Equal(DeliveryStatus.FAILED, result.Status);
        Assert.Equal("SMTP_AUTHENTICATION_FAILED", result.Code);
    }

    [Fact, UnitCase("FN-056-02", "UTCID03", "A", Pre = "Active configuration", Input = "recipient 'not-an-email'",
        Return = "Code EMAIL_DELIVERY_INVALID; nothing claimed or sent")]
    public async Task FN056_02_UTCID03_BadRecipient()
    {
        var store = new DeliveryStore();
        var result = await Deliver(store, new Smtp_(TransportCategory.Success), ResetMail("not-an-email"));
        Assert.Equal("EMAIL_DELIVERY_INVALID", result.Code);
        Assert.Equal(0, store.Claims);
    }

    [Fact, UnitCase("FN-056-02", "UTCID04", "B", Pre = "Request R1 already delivered", Input = "send R1 again",
        Return = "Stored result returned; SMTP not called again")]
    public async Task FN056_02_UTCID04_Replay()
    {
        var store = new DeliveryStore();
        var id = Guid.NewGuid();
        store.Done[id] = new EmailDeliveryResult(id, Guid.NewGuid(), DeliveryStatus.SENT, "SMTP_ACCEPTED");
        var smtp = new Smtp_(TransportCategory.Success);
        Assert.True((await Deliver(store, smtp, ResetMail(id: id))).Accepted);
        Assert.Null(smtp.Sent);
    }

    [Fact, UnitCase("FN-056-02", "UTCID05", "A", Pre = "SMTP connection drops with an exception", Input = "send test email",
        Return = "Status FAILED, code SMTP_PROVIDER_ERROR; failure recorded")]
    public async Task FN056_02_UTCID05_ProviderError()
    {
        var store = new DeliveryStore();
        var result = await Deliver(store, new Smtp_(TransportCategory.Success, crash: true), ResetMail());
        Assert.Equal("SMTP_PROVIDER_ERROR", result.Code);
        Assert.Equal(TransportCategory.ProviderError, store.Completed!.Category);
    }

    // FN-057-01 View templates and create email version
    [Fact, UnitCase("FN-057-01", "UTCID01", "N", Pre = "Template PASSWORD_RESET_EMAIL", Input = "subject 'Reset password'; body with {{actionUrl}} and {{expiresAt}}",
        Return = "Version content accepted")]
    public void FN057_01_UTCID01_ValidVersion()
        => Assert.Null(Record.Exception(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL",
            new NewTemplateVersion("Reset password", "<p>Use <a href=\"{{actionUrl}}\">this link</a> before {{expiresAt}}.</p>"))));

    [Fact, UnitCase("FN-057-01", "UTCID02", "A", Pre = "Template PASSWORD_RESET_EMAIL requires actionUrl", Input = "body without {{actionUrl}}",
        Return = "Rejected", Exception = "AdminFault 400 TEMPLATE_PLACEHOLDER_INVALID")]
    public void FN057_01_UTCID02_MissingRequired()
        => Assert.Equal("TEMPLATE_PLACEHOLDER_INVALID", Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL",
            new NewTemplateVersion("Reset password", "<p>Expires {{expiresAt}}</p>"))).Code);

    [Fact, UnitCase("FN-057-01", "UTCID03", "A", Pre = "Template PASSWORD_RESET_EMAIL", Input = "body uses unsupported {{password}}",
        Return = "Rejected", Exception = "AdminFault 400 TEMPLATE_PLACEHOLDER_INVALID")]
    public void FN057_01_UTCID03_UnknownPlaceholder()
        => Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL",
            new NewTemplateVersion("Reset", "<a href=\"{{actionUrl}}\">x</a> {{expiresAt}} {{password}}")));

    [Fact, UnitCase("FN-057-01", "UTCID04", "A", Pre = "Template PASSWORD_RESET_EMAIL", Input = "body contains <script>",
        Return = "Rejected", Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public void FN057_01_UTCID04_Script()
        => Assert.Equal("EMAIL_TEMPLATE_INVALID", Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL",
            new NewTemplateVersion("Reset", "<script>x()</script><a href=\"{{actionUrl}}\">x</a> {{expiresAt}}"))).Code);

    [Fact, UnitCase("FN-057-01", "UTCID05", "B", Pre = "Template DEMO_NOTICE", Input = "subject length 301",
        Return = "Rejected", Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public void FN057_01_UTCID05_Subject301()
        => Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("DEMO_NOTICE", new NewTemplateVersion(new string('S', 301), "<p>Hello</p>")));

    [Fact, UnitCase("FN-057-01", "UTCID06", "B", Pre = "Template DEMO_NOTICE", Input = "subject length 300", Return = "Version content accepted")]
    public void FN057_01_UTCID06_Subject300()
        => Assert.Null(Record.Exception(() => TemplatePolicy.Validate("DEMO_NOTICE", new NewTemplateVersion(new string('S', 300), "<p>Hello</p>"))));

    // FN-057-02 Activate email version
    private static NotificationTemplateVersion Version(bool active, DateTimeOffset? activatedAt) => new()
    {
        TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = Guid.NewGuid(), Channel = NotificationChannel.EMAIL, VersionNo = 2,
        SubjectTemplate = "Reset password", BodyTemplate = "<p>Body</p>", IsActive = active, CreatedAt = T0, ActivatedAt = activatedAt
    };

    [Fact, UnitCase("FN-057-02", "UTCID01", "N", Pre = "Version 2 created at T0", Input = "activate at T0+1m", Return = "Version valid as ACTIVE")]
    public void FN057_02_UTCID01_Activate() => Assert.Null(Record.Exception(() => NotificationRules.Validate(Version(true, T0.AddMinutes(1)))));

    [Fact, UnitCase("FN-057-02", "UTCID02", "A", Pre = "Version 2", Input = "IsActive=true without ActivatedAt",
        Return = "Rejected", Exception = "ArgumentException")]
    public void FN057_02_UTCID02_NoActivatedAt() => Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Version(true, null)));

    [Fact, UnitCase("FN-057-02", "UTCID03", "B", Pre = "Version 2 created at T0", Input = "ActivatedAt = T0-1m (before creation)",
        Return = "Rejected", Exception = "ArgumentException")]
    public void FN057_02_UTCID03_ActivatedBeforeCreated() => Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Version(true, T0.AddMinutes(-1))));

    [Fact, UnitCase("FN-057-02", "UTCID04", "N", Pre = "Active version of PASSWORD_RESET_EMAIL", Input = "render next email with variables",
        Return = "Subject from active version; actionUrl placed in link")]
    public void FN057_02_UTCID04_RenderActive()
    {
        var mail = new SafeTemplateRenderer().Render(new ActiveEmailTemplate("ACCOUNT", Guid.NewGuid(), Guid.NewGuid(), "PASSWORD_RESET_EMAIL",
            "Reset password", "<a href=\"{{actionUrl}}\">Reset</a> {{expiresAt}}"), ResetMail());
        Assert.Equal("Reset password", mail.Subject);
        Assert.Contains("https://bizconnect.vn/reset?t=1", mail.HtmlBody);
    }

    [Fact, UnitCase("FN-057-02", "UTCID05", "A", Pre = "Active version references {{companyName}} not allowed for PASSWORD_RESET_EMAIL", Input = "render",
        Return = "No email", Exception = "AdminFault 400 TEMPLATE_PLACEHOLDER_INVALID")]
    public void FN057_02_UTCID05_RenderInvalid()
        => Assert.Throws<AdminFault>(() => new SafeTemplateRenderer().Render(new ActiveEmailTemplate("ACCOUNT", Guid.NewGuid(), Guid.NewGuid(), "PASSWORD_RESET_EMAIL",
            "Reset", "<a href=\"{{actionUrl}}\">Reset</a> {{expiresAt}} {{companyName}}"), ResetMail()));
}
