using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.Observability;
using BizConnect.PlatformTenant.Application.Tenants;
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
        public List<string> RangeQueries { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            if (request.RequestUri.AbsolutePath.EndsWith("/query_range", StringComparison.Ordinal))
            {
                RangeQueries.Add(query);
                var parts = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
                long start = long.Parse(parts["start"]!), step = long.Parse(parts["step"]!);
                // gateway: first two samples only (the rest are missing); latency .75 s on the second (above 500 ms).
                var samples = query.Contains("histogram_quantile")
                    ? new object[] { new object[] { start, "0.2" }, new object[] { start + step, "0.75" } }
                    : new object[] { new object[] { start, "0" }, new object[] { start + step, "NaN" } };
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                    status = "success", data = new { resultType = "matrix", result = new[] { new { metric = new { job = "gateway" }, values = samples } } }
                }) });
            }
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
    private static IConfiguration Config(params (string Key, string Value)[] extra) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["Observability:PrometheusBaseUrl"] = "http://localhost:9090/", ["Observability:Services:0"] = "gateway",
            ["Observability:Services:1"] = "ai-service" }.Concat(extra.Select(x => new KeyValuePair<string,string?>(x.Key, x.Value)))).Build();

    [Fact]
    public async Task History_samples_each_step_converts_units_keeps_gaps_and_reports_thresholds()
    {
        var now = new DateTimeOffset(2035, 4, 1, 10, 32, 20, TimeSpan.Zero);
        var prometheus = new Prometheus(now);
        using var client = new HttpClient(prometheus);
        var reader = new PrometheusHealthReader(client, Config(), new TestEnvironment(), new AdjustableTimeProvider(now));
        var history = await reader.HistoryAsync("24h", default);
        Assert.Equal((300, 500d, .05), (history.StepSeconds, history.P95ThresholdMilliseconds, history.ErrorRateThreshold));
        Assert.Equal(new DateTimeOffset(2035, 4, 1, 10, 30, 0, TimeSpan.Zero), history.To);
        Assert.Equal(history.To.AddHours(-24), history.From);
        var gateway = history.Services[0];
        Assert.Equal(289, gateway.Points.Count);
        Assert.Equal((200d, 0d), (gateway.Points[0].P95Milliseconds!.Value, gateway.Points[0].ErrorRate!.Value));
        Assert.Equal(750, gateway.Points[1].P95Milliseconds);
        Assert.Null(gateway.Points[1].ErrorRate);            // NaN: no requests to divide by.
        Assert.Null(gateway.Points[2].P95Milliseconds);      // Missing sample stays a gap, never a fabricated 0.
        Assert.All(history.Services[1].Points, p => Assert.Null(p.P95Milliseconds));
        Assert.All(prometheus.RangeQueries, q => Assert.Contains("[300s]", q));

        var weekly = new Prometheus(now);
        using var weekClient = new HttpClient(weekly);
        var week = await new PrometheusHealthReader(weekClient, Config(), new TestEnvironment(), new AdjustableTimeProvider(now)).HistoryAsync("7d", default);
        Assert.Equal((3600, 169), (week.StepSeconds, week.Services[0].Points.Count));
        Assert.All(weekly.RangeQueries, q => Assert.Contains("[3600s]", q));

        var hourly = new Prometheus(now);
        using var hourClient = new HttpClient(hourly);
        var hour = await new PrometheusHealthReader(hourClient, Config(), new TestEnvironment(), new AdjustableTimeProvider(now)).HistoryAsync("1h", default);
        Assert.Equal((60, 61), (hour.StepSeconds, hour.Services[0].Points.Count));
        Assert.All(hourly.RangeQueries, q => Assert.Contains("[300s]", q));
    }

    [Fact]
    public async Task History_rejects_unknown_ranges_and_invalid_thresholds_and_honours_configured_ones()
    {
        var now = DateTimeOffset.UtcNow;
        using var client = new HttpClient(new Prometheus(now));
        var reader = new PrometheusHealthReader(client, Config(), new TestEnvironment(), new AdjustableTimeProvider(now));
        foreach (var range in new[] { "", "30d", "1H", "24h;drop" })
            await Assert.ThrowsAsync<BizConnect.PlatformTenant.Application.Common.ApplicationValidationException>(() => reader.HistoryAsync(range, default));
        var tuned = await new PrometheusHealthReader(client, Config(("Observability:P95ThresholdMilliseconds", "300"), ("Observability:ErrorRateThreshold", "0.02")),
            new TestEnvironment(), new AdjustableTimeProvider(now)).HistoryAsync("24h", default);
        Assert.Equal((300d, .02), (tuned.P95ThresholdMilliseconds, tuned.ErrorRateThreshold));
        var broken = new PrometheusHealthReader(client, Config(("Observability:P95ThresholdMilliseconds", "0")), new TestEnvironment(), new AdjustableTimeProvider(now));
        await Assert.ThrowsAsync<BizConnect.PlatformTenant.Application.Common.ApplicationValidationException>(() => broken.HistoryAsync("1h", default));
    }

    [Fact]
    public async Task Health_endpoint_is_sa_only()
    {
        await using var host = new PlatformTenantWebApplicationFactory();
        using var business = host.CreateAuthenticatedClient(role: "BUSINESS_OWNER");
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync("/api/admin/platform/system-health")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync("/api/admin/platform/system-health/history?range=24h")).StatusCode);
    }
}
