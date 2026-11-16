using BizConnect.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.Notification.Application;
using BizConnect.Notification.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.API.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using System.Text.Json.Serialization;

if (args.Contains("system-seed", StringComparer.Ordinal) && args is not ["system-seed"])
    throw new InvalidOperationException("Run system-seed alone; it never starts an API or workers.");
var builder = WebApplication.CreateBuilder(args.Where(x => x != "system-seed").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "notification-service");

builder.Services.AddGrpc();

builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = _ =>
    new BadRequestObjectResult(new ProblemDetails { Status = 400, Title = "INVALID_REQUEST", Extensions = { ["code"] = "INVALID_REQUEST" } }));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer",
        Description = "Requires a trusted identity adapter. Current runtime fails closed; arbitrary bearer text grants no access." });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [new OpenApiSecurityScheme { Reference = new() { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = Array.Empty<string>() });
});
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    if (!context.ProblemDetails.Extensions.ContainsKey("code")) context.ProblemDetails.Extensions["code"] = context.HttpContext.Response.StatusCode switch
    { 401 => "UNAUTHENTICATED", 403 => "FORBIDDEN", 404 => "NOT_FOUND", _ => "REQUEST_FAILED" };
});
builder.Services.AddExceptionHandler<AdminExceptionHandler>();
builder.Services.AddRateLimiter(options => options.AddPolicy<string, EmailConfigurationTestRateLimit>(EmailConfigurationTestRateLimit.Policy)
    .AddPolicy<string, MobilePushRateLimit>(MobilePushRateLimit.Policy));
builder.Services.AddHttpClient<ITrustedNotificationIdentity, IamNotificationIdentity>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.MaxResponseContentBufferSize = 65536;
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(5)
}).RemoveAllLoggers();
builder.Services.AddAuthentication(NotificationAuthentication.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, NotificationAuthentication>(NotificationAuthentication.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, InternalDeliveryAuthentication>(InternalDeliveryAuthentication.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, CompanyDeliveryAuthentication>(CompanyDeliveryAuthentication.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, B2BDeliveryAuthentication>(B2BDeliveryAuthentication.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, CommunityDeliveryAuthentication>(CommunityDeliveryAuthentication.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, InsightsDeliveryAuthentication>(InsightsDeliveryAuthentication.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, PlatformDeliveryAuthentication>(PlatformDeliveryAuthentication.SchemeName, _ => { });
builder.Services.AddAuthorization(options =>
{
    // Any active IAM account (live identity lookup), for its own inbox and notifications hub.
    options.AddPolicy(InAppProducerAuthorization.AccountPolicy, policy =>
        policy.AddAuthenticationSchemes(NotificationAuthentication.SchemeName).RequireAuthenticatedUser()
            .RequireClaim(System.Security.Claims.ClaimTypes.NameIdentifier));
    options.AddPolicy(InAppProducerAuthorization.Policy, policy =>
        policy.AddAuthenticationSchemes(CompanyDeliveryAuthentication.SchemeName, CommunityDeliveryAuthentication.SchemeName, InsightsDeliveryAuthentication.SchemeName, PlatformDeliveryAuthentication.SchemeName, B2BDeliveryAuthentication.SchemeName)
            .RequireAuthenticatedUser().RequireClaim("producer", InAppProducerAuthorization.Producers));
});
builder.Services.AddAuthorization(options => options.AddPolicy("MobileBusinessPush", policy =>
    policy.AddAuthenticationSchemes(NotificationAuthentication.SchemeName).RequireAuthenticatedUser()
        .RequireClaim("mobileBusiness", "true")));
builder.Services.AddSignalR(options => { options.EnableDetailedErrors = false; options.MaximumReceiveMessageSize = 4096; });
builder.Services.AddSingleton<BizConnect.Notification.Application.Features.InAppNotifications.IInAppNotificationPublisher,
    BizConnect.Notification.API.Realtime.SignalRInAppNotificationPublisher>();
builder.Services.AddAuthorization(options => options.AddPolicy(NotificationAuthentication.AdminPolicy, policy =>
    policy.AddAuthenticationSchemes(NotificationAuthentication.SchemeName).RequireAuthenticatedUser()
        .RequireAssertion(context => NotificationAuthentication.IsPlatformAdmin(context.User))));
builder.Services.AddAuthorization(options => options.AddPolicy(InternalDeliveryAuthentication.Policy, policy =>
    policy.AddAuthenticationSchemes(InternalDeliveryAuthentication.SchemeName).RequireAuthenticatedUser()
        .RequireClaim("producer", "iam-service")));
builder.Services.AddAuthorization(options => options.AddPolicy(CompanyDeliveryAuthentication.Policy, policy =>
    policy.AddAuthenticationSchemes(CompanyDeliveryAuthentication.SchemeName).RequireAuthenticatedUser()
        .RequireClaim("producer", "company-membership-service")));
builder.Services.AddHealthChecks();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);

builder.Services.AddBizConnectRedisBackplane(builder.Configuration, builder.Environment.EnvironmentName, "notifications");
builder.Services.AddSingleton<RedisRateSelector>(_ => context =>
{
    var policy = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName;
    var caller = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unauthenticated";
    return policy switch {
        EmailConfigurationTestRateLimit.Policy => new(policy, caller, EmailConfigurationTestRateLimit.PermitLimit, 60),
        MobilePushRateLimit.Policy => new(policy, caller, MobilePushRateLimit.PermitLimit, 60), _ => null };
});
builder.Services.AddPlatformStorageAuthentication("notification-service", "notification.tenant-storage.manage");
var app = builder.Build();
if (args is ["system-seed"])
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.Notification.Infrastructure.Persistence.NotificationDbContext>();
    using var seedScope = app.Services.CreateScope();
    await seedScope.ServiceProvider.GetRequiredService<BizConnect.Notification.Infrastructure.Persistence.Seeding.NotificationSeedService>().SeedAsync(CancellationToken.None);
    await app.DisposeAsync();
    return;
}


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
app.UseTenantDataScope();
app.UseAuthorization();
app.UseBizConnectRedis();
app.UseRateLimiter();
app.MapControllers();
app.MapTenantStorage();
app.MapHub<BizConnect.Notification.API.Realtime.NotificationsHub>(IamNotificationIdentity.NotificationsHubPath,
    options => options.CloseOnAuthenticationExpiration = true);
app.MapGrpcService<BizConnect.Notification.API.GrpcServices.GrpcNotificationEmailService>();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.Run();

public partial class Program { }
