using System.Text.Json;
using BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Queries.GetEmailConfiguration;

/// <summary>Returns configuration state while redacting stored SMTP credentials.</summary>
[Trait("Scope", "Core")]
public sealed class GetEmailConfigurationQueryHandlerTests
{
    [Trait("Type", "N")]
    [Fact]
    public async Task ShowsConfigurationWithoutTheSecret()
    {
        // Arrange
        var config = TestData.Configuration();
        config.CredentialKeyVersion = "private-key-version-marker";
        var store = new FakeEmailConfigurationStore { Current = config };

        // Act
        var state = await new GetEmailConfigurationQueryHandler(store).Handle(new GetEmailConfigurationQuery(), default);

        // Assert: view exposes only CredentialConfigured flag, never ciphertext or key version.
        Assert.True(state.Configured);
        Assert.True(state.Configuration!.CredentialConfigured);
        var viewType = state.Configuration.GetType();
        Assert.Null(viewType.GetProperty(nameof(config.CredentialCiphertext)));
        Assert.Null(viewType.GetProperty(nameof(config.CredentialKeyVersion)));

        // Check the wire representation too, including values exposed under another name.
        var json = JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain(nameof(config.CredentialCiphertext), json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(nameof(config.CredentialKeyVersion), json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToBase64String(config.CredentialCiphertext!), json);
        Assert.DoesNotContain(config.CredentialKeyVersion, json);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ReturnsUnconfiguredWhenNoConfigurationExists()
    {
        // Arrange
        var store = new FakeEmailConfigurationStore { Current = null };

        // Act
        var state = await new GetEmailConfigurationQueryHandler(store).Handle(new GetEmailConfigurationQuery(), default);

        // Assert
        Assert.False(state.Configured);
        Assert.Null(state.Configuration);
    }
}
