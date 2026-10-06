using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using BizConnect.Gateway.Security;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: false)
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
// Notification internal APIs are a service-to-service boundary, not public routes.
app.Use(async (context, next) =>
{
    if (NotificationInternalApiBoundary.IsBlocked(context.Request.Path))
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
    context.Response.OnStarting(() =>
    {
        PublicProxyHeaderPolicy.SanitizeResponse(context.Response.Headers);
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseHealthChecks("/health");
// Internal 404 and CORS preflight run first; health/unknown routes keep their
// semantics even when the shared public-proxy quota is exhausted.
if (trafficPolicy.RateLimitingEnabled)
    app.UseWhen(context => trafficPolicy.IsProxyRequest(context.Request.Path), branch => branch.UseRateLimiter());
await app.UseOcelot();
await app.RunAsync();

public partial class Program { }
