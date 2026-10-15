using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using BizConnect.Gateway.Security;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: false)
    .AddJsonFile($"ocelot.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables()
    .AddCommandLine(args);
builder.Services.AddOcelot(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddCors(options => options.AddPolicy(GatewayCorsPolicy.Name,
    GatewayCorsPolicy.Create(builder.Configuration)));
// Resolve after all host configuration providers have been applied; validate at startup.
builder.Services.AddSingleton(services => GatewayTrafficPolicy.Create(services.GetRequiredService<IConfiguration>()));
builder.Services.AddRateLimiter(_ => { });
builder.Services.AddOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>()
    .Configure<GatewayTrafficPolicy>((options, policy) => policy.ConfigureRateLimiter(options));

var app = builder.Build();
var trafficPolicy = app.Services.GetRequiredService<GatewayTrafficPolicy>();
trafficPolicy.ConfigureTimeout(app.Services);
app.UseExceptionHandler();
app.UseRouting();
// Service-to-service APIs are never public client routes.
app.Use(async (context, next) =>
{
    if (PublicInternalApiBoundary.IsBlocked(context.Request.Path))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    // A Production entry point must not publish Development backend docs.
    var segments = PublicInternalApiBoundary.Segments(context.Request.Path);
    if (app.Environment.IsProduction() && segments.Count >= 2
        && new[] { "swagger", "redoc", "docs", "openapi.json" }.Contains(segments[1], StringComparer.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next(context);
});
// Block internal routes before CORS can short-circuit OPTIONS. Normal preflight
// is answered locally; sanitation applies to requests that actually proxy.
app.UseCors(GatewayCorsPolicy.Name);
app.Use(async (context, next) =>
{
    PublicProxyHeaderPolicy.Sanitize(context.Request.Headers);
    PublicProxyHeaderPolicy.ForwardClientIp(context);
    context.Response.OnStarting(() =>
    {
        PublicProxyHeaderPolicy.SanitizeResponse(context.Response.Headers);
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseHealthChecks("/health");
app.UseHealthChecks("/health/live");
app.UseHealthChecks("/health/ready");
// Internal 404 and CORS preflight run first; health/unknown routes keep their
// semantics even when the shared public-proxy quota is exhausted.
if (trafficPolicy.RateLimitingEnabled)
    app.UseWhen(context => trafficPolicy.IsProxyRequest(context.Request.Path), branch => branch.UseRateLimiter());
// Realtime hubs (B2B chat, notifications) are proxied as WebSockets by the dedicated "/hubs" routes.
app.UseWebSockets();
await app.UseOcelot();
await app.RunAsync();

public partial class Program { }
