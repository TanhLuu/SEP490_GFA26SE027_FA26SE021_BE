using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands;

// FN-056-01 View, save and activate/deactivate email configuration
public sealed class SaveConfigurationTests
{
    private readonly FakeEmailConfigurationStore _store = new();
    private readonly FakeCredentialCipher _cipher = new();
    private readonly Guid _admin = Guid.NewGuid();

    private Task<EmailConfigurationView> Save(SaveEmailConfiguration request) =>
        new SaveConfigurationCommandHandler(_store, _cipher, new TestClock(TestData.T0.AddDays(1))).Handle(new SaveConfigurationCommand(request, _admin), default);

    private async Task Rejected(SaveEmailConfiguration request, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Save(request));
        Assert.Equal((status, code), (error.Status, error.Code));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-056-01", "UTCID02", "N", Pre = "No configuration yet", Input = "complete request, app password",
        Return = "Inactive default configuration created; password stored encrypted")]
    public async Task FN056_01_UTCID02_FirstSaveCreatesInactiveConfiguration()
    {
        var view = await Save(TestData.SaveRequest());

        Assert.Equal((CatalogStatus.INACTIVE, true, true), (view.Status, view.IsDefault, view.CredentialConfigured));
        Assert.Equal(["app-password-123"], _cipher.Protected);
    }

    [Fact, UnitCase("FN-056-01", "UTCID03", "N", Pre = "Configuration with a stored password, version 1", Input = "new host, no password",
        Return = "Host updated; stored password kept")]
    public async Task FN056_01_UTCID03_EmptyPasswordKeepsTheStoredOne()
    {
        var stored = (_store.Current = TestData.Configuration()).CredentialCiphertext;

        var view = await Save(TestData.SaveRequest(version: 1, credential: null) with { SmtpHost = "mail.bizconnect.vn" });

        Assert.Equal("mail.bizconnect.vn", view.SmtpHost);
        Assert.Same(stored, _store.Current.CredentialCiphertext);
    }

    [Fact, UnitCase("FN-056-01", "UTCID08", "A", Pre = "Configuration at version 3", Input = "request with version 2", Return = "Rejected",
        Exception = "AdminFault 409 CONCURRENCY_CONFLICT")]
    public Task FN056_01_UTCID08_StaleVersionIsAConflict()
    {
        _store.Current = TestData.Configuration();
        _store.Current.Version = 3;
        return Rejected(TestData.SaveRequest(version: 2), 409, "CONCURRENCY_CONFLICT");
    }

    [Fact, UnitCase("FN-056-01", "UTCID09", "A", Pre = "Configuration with a stored password", Input = "password '******' (UI mask)",
        Return = "Rejected", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public Task FN056_01_UTCID09_MaskedPasswordIsRejected()
    {
        _store.Current = TestData.Configuration();
        return Rejected(TestData.SaveRequest(version: 1, credential: "******"), 400, "EMAIL_CONFIGURATION_INVALID");
    }

    [Fact, UnitCase("FN-056-01", "UTCID15", "B", Pre = "None", Input = "port 0", Return = "Rejected", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public Task FN056_01_UTCID15_PortZeroIsRejected() => Rejected(TestData.SaveRequest() with { SmtpPort = 0 }, 400, "EMAIL_CONFIGURATION_INVALID");
}
