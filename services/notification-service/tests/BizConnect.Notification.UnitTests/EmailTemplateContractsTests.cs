using System.Text.Json;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class EmailTemplateContractsTests
{
    [Fact]
    public void Template_body_without_locale_binds_and_preserves_content_validation()
    {
        var request = JsonSerializer.Deserialize<NewTemplateVersion>(
            """{"subjectTemplate":"Security notice","bodyTemplate":"Open {{actionUrl}} before {{expiresAt}}"}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal("Security notice", request.SubjectTemplate);
        TemplatePolicy.Validate("PASSWORD_RESET_EMAIL", request);
        Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL", request with { BodyTemplate = "Missing link" }));
    }

    [Theory]
    [InlineData("EMAIL_VERIFICATION")]
    [InlineData("PASSWORD_RESET")]
    [InlineData("ASSOCIATION_ADMIN_WELCOME")]
    [InlineData("ASSOCIATION_STAFF_WELCOME")]
    [InlineData("MEMBERSHIP_INVITATION")]
    public async Task System_email_selects_template_and_replays_without_language_configuration(string code)
    {
        var store = new Store(); var transport = new Transport();
        var service = new EmailDeliveryService(store, new SafeTemplateRenderer(), transport);
        var request = new EmailDeliveryRequest(Guid.NewGuid(), code, Guid.NewGuid(), "recipient@example.test", "Recipient",
            Variables(code), Guid.NewGuid());
        var result = await service.DeliverEmailAsync(request);
        Assert.True(result.Accepted);
        Assert.Equal(code, store.TemplateCode);
        Assert.Equal(code, store.Claim!.TemplateCode);
        var replay = await service.DeliverEmailAsync(request);
        Assert.Equal(result, replay);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task Missing_active_template_fails_closed_without_claim_or_transport()
    {
        var store = new Store { MissingTemplate = true }; var transport = new Transport();
        var service = new EmailDeliveryService(store, new SafeTemplateRenderer(), transport);
        var result = await service.DeliverEmailAsync(new(Guid.NewGuid(), "PASSWORD_RESET", Guid.NewGuid(),
            "recipient@example.test", null, Variables("PASSWORD_RESET"), Guid.NewGuid()));
        Assert.False(result.Accepted); Assert.Equal("EMAIL_TEMPLATE_VERSION_NOT_ACTIVE", result.Code);
        Assert.Null(store.Claim); Assert.Equal(0, transport.Calls);
    }

    private static EmailVariable[] Variables(string code) => code switch
    {
        "ASSOCIATION_ADMIN_WELCOME" => [new("actionUrl", "https://app.example.test/login"), new("temporaryPassword", "Temporary1!")],
        "ASSOCIATION_STAFF_WELCOME" => [new("actionUrl", "https://app.example.test/login"), new("temporaryPassword", "Temporary1!"),
            new("roleName", "Nhân sự sự kiện"), new("inviterDisplayName", "Quản trị hiệp hội")],
        "MEMBERSHIP_INVITATION" => [new("actionUrl", "https://app.example.test/invitations"), new("companyName", "Company")],
        _ => [new("actionUrl", "https://app.example.test/action"), new("expiresAt", "2030-01-01T00:00:00Z")]
    };

    private sealed class Store : IEmailDeliveryStore
    {
        public bool MissingTemplate { get; init; }
        public string? TemplateCode { get; private set; }
        public DeliveryClaim? Claim { get; private set; }
        private EmailDeliveryResult? completed;
        private readonly Guid attempt = Guid.NewGuid();
        public Task<EmailDeliveryResult?> FindAsync(DeliveryIdentity identity, CancellationToken ct)
        {
            if (Claim is not null) Assert.Equal(Claim.TemplateCode, identity.TemplateCode);
            return Task.FromResult(completed);
        }
        public Task<EmailConnection> GetActiveConfigurationAsync(CancellationToken ct) => Task.FromResult(new EmailConnection(
            Guid.NewGuid(), Guid.NewGuid(), "mail.example.test", 25, SmtpSecurityMode.NONE, EmailAuthType.NONE,
            null, null, null, "sender@example.test", "BizConnect", null));
        public Task<ActiveEmailTemplate> GetActiveTemplateAsync(string code, CancellationToken ct)
        {
            TemplateCode = code;
            if (MissingTemplate) throw new AdminFault(409, "EMAIL_TEMPLATE_VERSION_NOT_ACTIVE");
            var body = code switch
            {
                "ASSOCIATION_ADMIN_WELCOME" => "{{temporaryPassword}} {{actionUrl}}",
                "ASSOCIATION_STAFF_WELCOME" => "{{roleName}} {{temporaryPassword}} {{actionUrl}}",
                "MEMBERSHIP_INVITATION" => "{{companyName}} {{actionUrl}}",
                _ => "{{actionUrl}} {{expiresAt}}"
            };
            return Task.FromResult(new ActiveEmailTemplate(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                DeliveryPolicy.PersistedCode(code), "System email", body));
        }
        public Task<(Guid? ClaimedAttemptId, EmailDeliveryResult? Existing)> ClaimAsync(DeliveryClaim claim, CancellationToken ct)
        {
            Claim = claim;
            return Task.FromResult<(Guid?, EmailDeliveryResult?)>((attempt, null));
        }
        public Task CompleteAsync(Guid id, EmailTransportResult result, CancellationToken ct)
        {
            completed = new(Claim!.RequestId, id, DeliveryStatus.SENT, "SMTP_ACCEPTED");
            return Task.CompletedTask;
        }
    }

    private sealed class Transport : IEmailTransport
    {
        public int Calls { get; private set; }
        public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct) => throw new NotSupportedException();
        public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new EmailTransportResult(TransportCategory.Success));
        }
    }
}
