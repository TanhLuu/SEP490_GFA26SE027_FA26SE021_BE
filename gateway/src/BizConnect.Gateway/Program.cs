using BizConnect.Caching;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using BizConnect.Gateway.Caching;
using BizConnect.Gateway.Security;
using BizConnect.Http;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "gateway");
builder.Services.AddSingleton<RedisRateSelector>(sp => context =>
{
    var policy = sp.GetRequiredService<GatewayTrafficPolicy>();
    return policy.RateLimitingEnabled && policy.IsProxyRequest(context.Request.Path) && CallerAddress.Key(context) is { } caller
        ? new RedisRateRule("public-proxy", caller, policy.PermitLimit!.Value, policy.WindowSeconds!.Value) : null;
});
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: false)
    .AddJsonFile($"ocelot.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables()
    .AddCommandLine(args);
builder.Services.AddOcelot(builder.Configuration);
builder.Services.AddHttpClient("tenant-site-lookup", client =>
    { client.Timeout = TimeSpan.FromSeconds(3); client.MaxResponseContentBufferSize = 65536; })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddSingleton(sp => new TenantHostBoundary(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("tenant-site-lookup"),
    sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IWebHostEnvironment>()));
builder.Services.AddHealthChecks();
// Anonymous public reads are answered from memory for a few seconds (PublicReadCachePolicy).
builder.Services.AddOutputCache(options =>
{
    options.AddBasePolicy(new PublicReadCachePolicy(PublicReadCachePolicy.Lifetime(builder.Configuration)));
    options.MaximumBodySize = 1024 * 1024;
    options.SizeLimit = 64 * 1024 * 1024;
});
builder.Services.AddProblemDetails();
builder.Services.AddCors(options => options.AddPolicy(GatewayCorsPolicy.Name,
    GatewayCorsPolicy.Create(builder.Configuration)));
// Resolve after all host configuration providers have been applied; validate at startup.
builder.Services.AddSingleton(services => GatewayTrafficPolicy.Create(services.GetRequiredService<IConfiguration>()));
builder.Services.AddTrustedProxies(builder.Configuration);
builder.Services.AddSingleton(services => CallerAddress.Create(services.GetRequiredService<IConfiguration>()));
builder.Services.AddRateLimiter(_ => { });
builder.Services.AddOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>()
    .Configure<GatewayTrafficPolicy>((options, policy) => policy.ConfigureRateLimiter(options));

var app = builder.Build();
var trafficPolicy = app.Services.GetRequiredService<GatewayTrafficPolicy>();
trafficPolicy.ConfigureTimeout(app.Services);
var callerAddress = app.Services.GetRequiredService<CallerAddress>();
app.UseExceptionHandler();
app.UseForwardedHeaders();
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
    if (PrivateMessageUploadPolicy.IsUpload(context.Request.Path, context.Request.Method))
    {
        var limit = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (limit is { IsReadOnly: false }) limit.MaxRequestBodySize = PrivateMessageUploadPolicy.MaxBytes;
    }
    await next(context);
});
// Block internal routes before CORS can short-circuit OPTIONS. Normal preflight
// is answered locally; sanitation applies to requests that actually proxy.
app.UseCors(GatewayCorsPolicy.Name);
// Validate WebSocket upgrades before header sanitation and Ocelot inspect the request.
app.UseWebSockets();
app.Use(async (context, next) =>
{
    var isWebSocketRequest = context.WebSockets.IsWebSocketRequest;
    // Before sanitation removes the header that names the visitor.
    callerAddress.Resolve(context);
    PublicProxyHeaderPolicy.Sanitize(context.Request.Headers, isWebSocketRequest);
    PublicProxyHeaderPolicy.ForwardClientIp(context);
    context.Response.OnStarting(() =>
    {
        PublicProxyHeaderPolicy.SanitizeResponse(context.Response.Headers,
            isWebSocketRequest && context.Response.StatusCode == StatusCodes.Status101SwitchingProtocols);
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseHealthChecks("/health");
app.UseHealthChecks("/health/live");
app.UseHealthChecks("/health/ready");
// Internal 404 and CORS preflight run first; health/unknown routes keep their
// semantics even when the caller's public-proxy quota is exhausted.
app.UseBizConnectRedis();
if (trafficPolicy.RateLimitingEnabled)
    app.UseWhen(context => trafficPolicy.IsProxyRequest(context.Request.Path), branch => branch.UseRateLimiter());
// Apply existing proxy rate limits before making any additional IAM/site lookup.
app.Use((context, next) => app.Services.GetRequiredService<TenantHostBoundary>().InvokeAsync(context, next));
// After every boundary check, so only requests that would reach Ocelot are cached or served from cache.
app.UseOutputCache();
await app.UseOcelot();
await app.RunAsync();

public partial class Program { }
