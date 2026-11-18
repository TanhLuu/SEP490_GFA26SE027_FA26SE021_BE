using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Infrastructure.External;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration;

public sealed class ObservedEngagementTrainingReaderTests
{
    [Fact]
    public async Task ReloadForwardsTheAuthenticatedSessionOnlyToTheAllowedOwnerEndpoint()
    {
        var handler = new Owner();
        var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        context.HttpContext.Request.Headers.Authorization = "Bearer unit-test-session";
        var reader = new ObservedEngagementTrainingReader(new HttpClient(handler), context, Configuration("https://insights.test/"));
        var data = await reader.ReadAsync("correlation", default);
        Assert.Equal("verified-csv", data.Csv);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("http://insights.test/")]
    [InlineData("https://another.test/")]
    public async Task InvalidDestinationReceivesNoSessionToken(string url)
    {
        var handler = new Owner();
        var reader = new ObservedEngagementTrainingReader(new HttpClient(handler), new HttpContextAccessor(), Configuration(url));
        await Assert.ThrowsAsync<AiAdministrationFailure>(() => reader.ReadAsync("correlation", default));
        Assert.Equal(0, handler.Calls);
    }

    private static IConfiguration Configuration(string url) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["EngagementTraining:InsightsBaseUrl"] = url, ["EngagementTraining:AllowedAuthority"] = "insights.test"
    }).Build();

    private sealed class Owner : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal("https://insights.test/api/admin/insights/engagement-training-data", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer unit-test-session", request.Headers.Authorization!.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new AiObservedTrainingData("verified-csv", "PAID_MEMBERSHIP_TERMS_V1"))
            });
        }
    }
}
