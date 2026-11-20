using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands.SaveConfiguration;

public sealed class SaveConfigurationCommandHandlerTests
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

    [Fact]
    public async Task FirstSaveCreatesInactiveConfiguration()
    {
        var view = await Save(TestData.SaveRequest());

        Assert.Equal((CatalogStatus.INACTIVE, true, true), (view.Status, view.IsDefault, view.CredentialConfigured));
        Assert.Equal(["app-password-123"], _cipher.Protected);
    }

    [Fact]
    public async Task EmptyPasswordKeepsTheStoredOne()
    {
        var stored = (_store.Current = TestData.Configuration()).CredentialCiphertext;

        var view = await Save(TestData.SaveRequest(version: 1, credential: null) with { SmtpHost = "mail.bizconnect.vn" });

        Assert.Equal("mail.bizconnect.vn", view.SmtpHost);
        Assert.Same(stored, _store.Current.CredentialCiphertext);
    }

    [Fact]
    public Task StaleVersionIsAConflict()
    {
        _store.Current = TestData.Configuration();
        _store.Current.Version = 3;
        return Rejected(TestData.SaveRequest(version: 2), 409, "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public Task MaskedPasswordIsRejected()
    {
        _store.Current = TestData.Configuration();
        return Rejected(TestData.SaveRequest(version: 1, credential: "******"), 400, "EMAIL_CONFIGURATION_INVALID");
    }

    [Fact]
    public Task PortZeroIsRejected() => Rejected(TestData.SaveRequest() with { SmtpPort = 0 }, 400, "EMAIL_CONFIGURATION_INVALID");
}
