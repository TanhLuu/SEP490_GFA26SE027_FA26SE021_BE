using System.Globalization;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BizConnect.PlatformTenant.Infrastructure;

public sealed class PrometheusHealthReader(HttpClient http, IConfiguration config, IHostEnvironment environment, TimeProvider clock) : ISystemHealthReader
{
    private const string Latency = "histogram_quantile(0.95, sum by(job,le) (rate(bizconnect_request_duration_seconds_bucket[{0}])))";
    private const string Errors = "(sum by(job) (rate(bizconnect_request_duration_seconds_count{{status_class=\"5xx\"}}[{0}])) or on(job) (0 * sum by(job) (rate(bizconnect_request_duration_seconds_count[{0}])))) / sum by(job) (rate(bizconnect_request_duration_seconds_count[{0}]))";

    public async Task<SystemHealth> ReadAsync(CancellationToken ct)
    {
        var url = BaseUrl();
        var services = Services();
        var now = clock.GetUtcNow();
        var heartbeat = Query(url, "max by(job) (bizconnect_heartbeat_seconds)", ct);
        var uptime = Query(url, "max by(job) (bizconnect_uptime_seconds)", ct);
        var latency = Query(url, string.Format(CultureInfo.InvariantCulture, Latency, "5m"), ct);
        var errors = Query(url, string.Format(CultureInfo.InvariantCulture, Errors, "5m"), ct);
        await Task.WhenAll(heartbeat, uptime, latency, errors);
        double? Value(Dictionary<string,double> data, string name) => data.TryGetValue(name, out var value) && double.IsFinite(value) ? value : null;
        return new(now, services.Select(service => {
            var seen = Value(heartbeat.Result, service);
            var reporting = seen is not null && seen <= now.ToUnixTimeSeconds() + 5 && seen >= now.ToUnixTimeSeconds() - 30;
            return new ServiceHealth(service, reporting, reporting ? Value(uptime.Result, service) : null,
                reporting ? Value(latency.Result, service) * 1000 : null, reporting ? Value(errors.Result, service) : null,
                seen is >= 0 and < 253402300799 ? DateTimeOffset.FromUnixTimeSeconds((long)seen) : null);
        }).ToArray());
    }

    public async Task<SystemHealthHistory> HistoryAsync(string range, CancellationToken ct)
    {
        if (!SystemHealthRanges.All.TryGetValue(range ?? "", out var window))
            throw new ApplicationValidationException("Khoảng thời gian không hợp lệ. Chọn 1h, 24h hoặc 7d.");
        var url = BaseUrl();
        var services = Services();
        var step = (long)window.Step.TotalSeconds;
        // Align to the step so repeated refreshes reuse the same sample instants.
        var end = clock.GetUtcNow().ToUnixTimeSeconds() / step * step;
        var start = end - (long)window.Window.TotalSeconds;
        // Each sample covers at least 5 minutes of requests, and never less than its own step.
        var rateWindow = $"{Math.Max(300, step)}s";
        var latency = QueryRange(url, string.Format(CultureInfo.InvariantCulture, Latency, rateWindow), start, end, step, ct);
        var errors = QueryRange(url, string.Format(CultureInfo.InvariantCulture, Errors, rateWindow), start, end, step, ct);
        await Task.WhenAll(latency, errors);
        var (p95Threshold, errorThreshold) = Thresholds();
        var instants = Enumerable.Range(0, (int)((end - start) / step) + 1).Select(i => start + i * step).ToArray();
        return new(range!, DateTimeOffset.FromUnixTimeSeconds(start), DateTimeOffset.FromUnixTimeSeconds(end), (int)step,
            p95Threshold, errorThreshold, services.Select(service => new ServiceHealthHistory(service, instants.Select(at => new HealthPoint(
                DateTimeOffset.FromUnixTimeSeconds(at),
                Sample(latency.Result, service, at) * 1000,
                Sample(errors.Result, service, at))).ToArray())).ToArray());
    }

    private static double? Sample(Dictionary<string, Dictionary<long, double>> data, string service, long at) =>
        data.TryGetValue(service, out var series) && series.TryGetValue(at, out var value) && double.IsFinite(value) ? value : null;

    private Uri BaseUrl()
    {
        if (!Uri.TryCreate(config["Observability:PrometheusBaseUrl"], UriKind.Absolute, out var url) || url.AbsolutePath != "/" ||
            url.UserInfo.Length != 0 || url.Query.Length != 0 || url.Fragment.Length != 0 ||
            url.Scheme != "https" && !(environment.IsDevelopment() && url.Scheme == "http" && url.IsLoopback))
            throw new ApplicationValidationException("Kết nối Prometheus chưa được cấu hình hợp lệ.");
        return url;
    }

    private string[] Services()
    {
        var services = config.GetSection("Observability:Services").Get<string[]>() ?? [];
        if (services.Length is 0 or > 50 || services.Any(x => x.Length is 0 or > 80 || !x.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')))
            throw new ApplicationValidationException("Danh sách dịch vụ giám sát chưa được cấu hình hợp lệ.");
        return services.Distinct(StringComparer.Ordinal).ToArray();
    }

    private (double P95Milliseconds, double ErrorRate) Thresholds()
    {
        var p95 = config.GetValue("Observability:P95ThresholdMilliseconds", SystemHealthThresholds.DefaultP95Milliseconds);
        var errors = config.GetValue("Observability:ErrorRateThreshold", SystemHealthThresholds.DefaultErrorRate);
        if (!double.IsFinite(p95) || p95 is <= 0 or > 60000 || !double.IsFinite(errors) || errors is <= 0 or > 1)
            throw new ApplicationValidationException("Ngưỡng giám sát chưa được cấu hình hợp lệ.");
        return (p95, errors);
    }

    private async Task<Dictionary<string,double>> Query(Uri url, string query, CancellationToken ct)
    {
        using var json = await Prometheus(new Uri(url, "api/v1/query?query=" + Uri.EscapeDataString(query)), ct);
        var result = new Dictionary<string,double>(StringComparer.Ordinal);
        foreach (var row in json.RootElement.GetProperty("data").GetProperty("result").EnumerateArray())
            if (row.GetProperty("metric").TryGetProperty("job", out var job) && job.GetString() is { } service &&
                double.TryParse(row.GetProperty("value")[1].GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                result[service] = value;
        return result;
    }

    private async Task<Dictionary<string, Dictionary<long, double>>> QueryRange(Uri url, string query, long start, long end, long step, CancellationToken ct)
    {
        using var json = await Prometheus(new Uri(url, FormattableString.Invariant(
            $"api/v1/query_range?query={Uri.EscapeDataString(query)}&start={start}&end={end}&step={step}")), ct);
        var result = new Dictionary<string, Dictionary<long, double>>(StringComparer.Ordinal);
        foreach (var row in json.RootElement.GetProperty("data").GetProperty("result").EnumerateArray())
        {
            if (!row.GetProperty("metric").TryGetProperty("job", out var job) || job.GetString() is not { } service) continue;
            var series = result[service] = [];
            foreach (var sample in row.GetProperty("values").EnumerateArray())
                if (double.TryParse(sample[1].GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                    series[(long)sample[0].GetDouble()] = value;
        }
        return result;
    }

    private async Task<JsonDocument> Prometheus(Uri request, CancellationToken ct)
    {
        using var response = await http.GetAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        if (json.RootElement.GetProperty("status").GetString() != "success")
        {
            json.Dispose();
            throw new HttpRequestException("PROMETHEUS_QUERY_FAILED");
        }
        return json;
    }
}
