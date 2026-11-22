using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace BizConnect.Observability;

/// <summary>Deliberately small, bounded metric surface: no path, query, user, tenant, exception text or request data.</summary>
public static class ObservabilityExtensions
{
    public static WebApplicationBuilder AddBizConnectObservability(this WebApplicationBuilder builder, string service)
    {
        if (!builder.Configuration.GetValue("Observability:Enabled", false)) return builder;
        var endpoint = builder.Configuration["Observability:MetricsEndpoint"];
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.UserInfo.Length != 0 ||
            uri.Scheme != "https" && !(builder.Environment.IsDevelopment() && uri.Scheme == "http" &&
                (uri.IsLoopback || uri.Host == "prometheus" && builder.Configuration.GetValue("Observability:AllowDevelopmentHttp", false))))
            throw new InvalidOperationException("Observability requires HTTPS or an explicitly allowed Development metrics endpoint.");
        builder.Services.AddSingleton<ServiceMetrics>();
        builder.Services.AddTransient<IStartupFilter, MetricsStartup>();
        // BizConnect.Redis: cache hit/miss/coalesced/error counts and Redis latency, labelled by service prefix and feature.
        builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource.Clear().AddService(service,
            serviceInstanceId: Guid.NewGuid().ToString("N")))
            .WithMetrics(metrics => metrics.AddMeter(ServiceMetrics.Name, "BizConnect.Redis")
                .AddView("bizconnect_request_duration", new ExplicitBucketHistogramConfiguration {
                    Boundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 60, 120] })
                .AddOtlpExporter((options, reader) => {
                    options.Endpoint = uri; options.Protocol = OtlpExportProtocol.HttpProtobuf; options.TimeoutMilliseconds = 3000;
                    reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 5000;
                    reader.PeriodicExportingMetricReaderOptions.ExportTimeoutMilliseconds = 3000;
                }));
        return builder;
    }

    private sealed class MetricsStartup : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app => {
            var metrics = app.ApplicationServices.GetRequiredService<ServiceMetrics>();
            app.Use(async (context, downstream) => {
                if (context.Request.Path.StartsWithSegments("/health")) { await downstream(); return; }
                var started = Stopwatch.GetTimestamp(); var failed = false;
                try { await downstream(); }
                catch { failed = true; throw; }
                finally
                {
                    // Only regular API requests: an accepted WebSocket (101) or an SSE stream lasts as long as the
                    // connection stays open, which is not response latency. Failures before either starts still count.
                    var longLived = context.Response.StatusCode == StatusCodes.Status101SwitchingProtocols ||
                        context.Response.ContentType?.StartsWith("text/event-stream", StringComparison.OrdinalIgnoreCase) == true;
                    if (!longLived) metrics.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, failed ? 500 : context.Response.StatusCode);
                }
            });
            next(app);
        };
    }
}

public sealed class ServiceMetrics : IDisposable
{
    public const string Name = "BizConnect.Service";
    private readonly Meter meter = new(Name);
    private readonly Histogram<double> duration;
    private readonly long started = Stopwatch.GetTimestamp();
    public ServiceMetrics()
    {
        duration = meter.CreateHistogram<double>("bizconnect_request_duration", "s");
        meter.CreateObservableGauge("bizconnect_uptime", () => Stopwatch.GetElapsedTime(started).TotalSeconds, "s");
        meter.CreateObservableGauge("bizconnect_heartbeat", () => DateTimeOffset.UtcNow.ToUnixTimeSeconds(), "s");
    }
    public void Record(double seconds, int status) => duration.Record(seconds,
        new KeyValuePair<string, object?>("status_class", status >= 500 ? "5xx" : status >= 400 ? "4xx" : status >= 300 ? "3xx" : "2xx"));
    public void Dispose() => meter.Dispose();
}
