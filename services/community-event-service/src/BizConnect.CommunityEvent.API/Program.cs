using BizConnect.Caching;
using BizConnect.CommunityEvent.Application;
using BizConnect.CommunityEvent.Infrastructure;
using BizConnect.CommunityEvent.API;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.Tenancy;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "community-event-service");
builder.Services.AddSingleton<BizConnect.CommunityEvent.API.Integration.NotificationBrokerPublisher>();
// Private engagement reads carry at most 16 KiB of membership-period JSON before URL encoding.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestLineSize = 64 * 1024);
// Framework exception logging includes raw exception messages; our handler logs only status/trace.
builder.Logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
    });
});
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddSecurity(builder.Configuration);
builder.Services.AddHealthChecks().AddCheck<DatabaseReadiness>("database", tags: ["ready"]);
builder.Services.AddApplication();
builder.Services.AddMediatR(configuration =>
    configuration.RegisterServicesFromAssembly(typeof(BizConnect.CommunityEvent.Application.DependencyInjection).Assembly));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCommunityIntegrations();

builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.CommunityEvent.API.GrpcServices.GrpcFaultInterceptor>());
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,BizConnect.CommunityEvent.API.Security.InsightsReadAuthentication>("InsightsRead",_=>{});
builder.Services.AddPlatformStorageAuthentication("community-event-service", "community.tenant-storage.manage");
var app = builder.Build();

if (args is ["tenant-schemas", ..])
{
    Environment.ExitCode = await TenantSchemaHttp.RunCommandAsync(app.Services, args[1..], Console.Out, CancellationToken.None);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Enable only when an HTTPS endpoint or trusted TLS proxy is configured.
if (app.Configuration.GetValue<bool>("HttpsRedirection:Enabled"))
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
// Every Community query of an association request runs in that association's storage (schema or row scope).
app.UseTenantDataScope();
app.Use(async (context, next) =>
{
    var actor = context.RequestServices.GetRequiredService<BizConnect.CommunityEvent.Application.Security.ICurrentActor>();
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method)
        && actor.IsAuthenticated && actor.TenantId is { } tenant && !context.Request.Path.StartsWithSegments("/api/internal"))
        await context.RequestServices.GetRequiredService<BizConnect.CommunityEvent.Application.Security.ICommunityPackagePolicy>()
            .RequireOperationalAsync(tenant, context.RequestAborted);
    await next(context);
});
app.UseAuthorization();
app.UseBizConnectRedis();
app.MapGrpcService<BizConnect.CommunityEvent.API.GrpcServices.GrpcInsightsSyncService>();
app.MapControllers();
app.MapTenantStorage();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.Run();

public partial class Program { }

