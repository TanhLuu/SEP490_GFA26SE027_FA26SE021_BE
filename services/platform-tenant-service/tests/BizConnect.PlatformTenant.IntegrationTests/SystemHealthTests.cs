using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.Observability;
using BizConnect.PlatformTenant.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class SystemHealthTests
{
    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "health-tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Prometheus(DateTimeOffset now) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            double value = query.Contains("heartbeat") ? now.ToUnixTimeSeconds() : query.Contains("uptime") ? 3600 : query.Contains("histogram_quantile") ? .25 : .01;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                status = "success", data = new { result = new[] { new { metric = new { job = "gateway" }, value = new object[] { now.ToUnixTimeSeconds(), value.ToString(System.Globalization.CultureInfo.InvariantCulture) } } } }
            }) });
        }
    }
    [Fact]
    public async Task Health_reads_prometheus_converts_units_and_does_not_call_missing_services_healthy()
    {
        var now = DateTimeOffset.UtcNow;
        using var client = new HttpClient(new Prometheus(now));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["Observability:PrometheusBaseUrl"] = "http://localhost:9090/", ["Observability:Services:0"] = "gateway",
            ["Observability:Services:1"] = "ai-service" }).Build();
        var reader = new PrometheusHealthReader(client, config, new TestEnvironment(), new AdjustableTimeProvider(now));
        var data = await reader.ReadAsync(default);
        Assert.True(data.Services[0].Reporting); Assert.Equal(250, data.Services[0].P95Milliseconds);
        Assert.Equal(.01, data.Services[0].ErrorRate); Assert.Equal(3600, data.Services[0].UptimeSeconds);
        Assert.False(data.Services[1].Reporting); Assert.Null(data.Services[1].P95Milliseconds);
    }
    [Fact]
    public void Metric_measurements_export_only_status_class_never_request_identifiers()
    {
        var labels = new List<KeyValuePair<string,object?>>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, owner) => { if (instrument.Meter.Name == ServiceMetrics.Name) owner.EnableMeasurementEvents(instrument); };
        listener.SetMeasurementEventCallback<double>((_, _, tags, _) => labels.AddRange(tags.ToArray()));
        listener.Start(); using var metrics = new ServiceMetrics(); metrics.Record(.12, 503);
        Assert.Equal("status_class", Assert.Single(labels).Key); Assert.Equal("5xx", labels[0].Value);
    }
    [Fact]
    public async Task Health_endpoint_is_sa_only()
    {
        await using var host = new PlatformTenantWebApplicationFactory();
        using var business = host.CreateAuthenticatedClient(role: "BUSINESS_OWNER");
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync("/api/admin/platform/system-health")).StatusCode);
    }
}
