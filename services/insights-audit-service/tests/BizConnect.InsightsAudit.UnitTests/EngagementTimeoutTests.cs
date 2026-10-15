using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class EngagementTimeoutTests
{
    private static ServiceProvider Services(string? seconds)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=insights_audit_db;Username=test"
        };
        if (seconds is not null) values["AiNarrative:TimeoutSeconds"] = seconds;
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new ServiceCollection().AddInfrastructure(config).BuildServiceProvider();
    }

    [Theory]
    [InlineData(null, 180)]
    [InlineData("85", 85)]
    [InlineData("1.5", 1.5)]
    public void NarrativeHttpClientUsesConfiguredTimeoutWithoutOpeningDatabase(string? seconds, double expected)
    {
        using var services = Services(seconds);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(IEngagementNarrative));
        Assert.Equal(TimeSpan.FromSeconds(expected), client.Timeout);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("301")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void InvalidTimeoutIsRejectedBeforeAnyRequest(string seconds)
    {
        using var services = Services(seconds);
        Assert.Throws<InvalidOperationException>(() => services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(IEngagementNarrative)));
    }
}
