using BizConnect.Observability;
using Microsoft.Extensions.Configuration;

var cases = new[] {
    ("Development", "http://127.0.0.1:9090/api/v1/otlp/v1/metrics", false, true),
    ("Development", "http://prometheus:9090/api/v1/otlp/v1/metrics", true, true),
    ("Development", "http://prometheus:9090/api/v1/otlp/v1/metrics", false, false),
    ("Production", "http://prometheus:9090/api/v1/otlp/v1/metrics", true, false),
    ("Production", "http://127.0.0.1:9090/api/v1/otlp/v1/metrics", true, false),
    ("Development", "http://other-host:9090/api/v1/otlp/v1/metrics", true, false),
    ("Development", "http://user:pass@prometheus:9090/api/v1/otlp/v1/metrics", true, false),
    ("Production", "https://metrics.example.test/api/v1/otlp/v1/metrics", false, true),
};
foreach (var (environment, endpoint, allowHttp, expected) in cases)
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment, Args = [] });
    builder.Configuration.Sources.Clear();
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
        ["Observability:Enabled"] = "true", ["Observability:MetricsEndpoint"] = endpoint,
        ["Observability:AllowDevelopmentHttp"] = allowHttp.ToString(),
    });
    var accepted = true;
    try { builder.AddBizConnectObservability("compose-check"); }
    catch (InvalidOperationException) { accepted = false; }
    if (accepted != expected) throw new Exception($"Unexpected metrics policy for {environment}: {endpoint}");
}
Console.WriteLine($"Passed {cases.Length} .NET metrics endpoint checks.");
