using System.Net;
using System.Text.Json;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class B2BNotificationSenderTests
{
    [Theory]
    [InlineData("http://notification.invalid/", "Development")]
    [InlineData("http://127.0.0.1:5701/", "Production")]
    [InlineData("https://notification.invalid/unexpected-path", "Production")]
    [InlineData("https://notification.invalid/?unexpected=query", "Production")]
    public async Task InvalidDestinationNeverReceivesTheProducerCredential(string root, string environment)
    {
        var handler = new CaptureHandler();
        using var client = new HttpClient(handler);
        var sender = new B2BNotificationSender(client, Config(root), new EnvironmentStub(environment));
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(Notice(), default));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task DeliveryUsesItsOwnProducerHeadersAndTheOriginalEventIdentity()
    {
        var handler = new CaptureHandler();
        using var client = new HttpClient(handler);
        var notice = Notice();
        await new B2BNotificationSender(client, Config("http://127.0.0.1:5701/"), new EnvironmentStub("Development"))
            .SendAsync(notice, default);
        Assert.Equal(1, handler.Calls);
        Assert.Equal("/api/internal/notifications/in-app", handler.Path);
        Assert.Equal("test-b2b", handler.KeyId);
        Assert.False(handler.HasCompanyCredential);
        using var payload = JsonDocument.Parse(handler.Body!);
        Assert.Equal(notice.EventId, payload.RootElement.GetProperty("eventId").GetGuid());
        Assert.Equal("B2B_CONNECTION", payload.RootElement.GetProperty("objectType").GetString());
    }

    private static B2BNotice Notice() => new(Guid.NewGuid(), "B2B_CONNECTION_UPDATED", null,
        "Lời mời mới", "Mở giao thương để xem lời mời.", "B2B_CONNECTION", Guid.NewGuid(), [Guid.NewGuid()]);
    private static IConfiguration Config(string root) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["NotificationInApp:BaseUrl"] = root,
        ["NotificationInApp:KeyId"] = "test-b2b",
        ["NotificationInApp:Credential"] = new('x', 64),
    }).Build();

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Path { get; private set; }
        public string? KeyId { get; private set; }
        public string? Body { get; private set; }
        public bool HasCompanyCredential { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++; Path = request.RequestUri?.AbsolutePath;
            KeyId = request.Headers.GetValues("X-B2B-Delivery-KeyId").Single();
            HasCompanyCredential = request.Headers.Contains("X-Company-Delivery-Credential");
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new(HttpStatusCode.OK);
        }
    }
    private sealed class EnvironmentStub(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "B2BNotificationTests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
