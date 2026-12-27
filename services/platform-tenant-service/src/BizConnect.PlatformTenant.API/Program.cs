using BizConnect.Persistence;
using BizConnect.Tenancy;

using BizConnect.Caching;
using BizConnect.Http;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.API.ErrorHandling;
using BizConnect.PlatformTenant.Application;
using BizConnect.PlatformTenant.API.Extensions;
using BizConnect.PlatformTenant.Infrastructure;

if (args.Contains("system-seed", StringComparer.Ordinal) && args is not ["system-seed"])
    throw new InvalidOperationException("Run system-seed alone; it never starts an API or workers.");
var builder = WebApplication.CreateBuilder(args.Where(x => x != "--sync-ai-entitlements" && x != "system-seed").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "platform-tenant-service");
// Audit records keep the address of the person, not of the Gateway.
builder.Services.AddTrustedProxies(builder.Configuration, trustLoopback: true);
builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.PlatformTenant.API.GrpcServices.GrpcFaultInterceptor>());
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPlatformTenantAuthentication(builder.Configuration);
builder.Services.AddPlatformTenantSwagger();
builder.Services.AddPlatformTenantHealthChecks();
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.PlatformTenant.API.Authentication.CompanyQuotaAuthentication.SchemeName, BizConnect.PlatformTenant.API.Authentication.CompanyQuotaAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.PlatformTenant.API.Authentication.CommunityLookupAuthentication.SchemeName, BizConnect.PlatformTenant.API.Authentication.CommunityLookupAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.PlatformTenant.API.Authentication.B2BLookupAuthentication.SchemeName, BizConnect.PlatformTenant.API.Authentication.B2BLookupAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.PlatformTenant.API.Security.InsightsReadAuthentication.SchemeName, BizConnect.PlatformTenant.API.Security.InsightsReadAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.PlatformTenant.API.Authentication.BillingActivityAuthentication.SchemeName, BizConnect.PlatformTenant.API.Authentication.BillingActivityAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.PlatformTenant.API.Authentication.IamTenantActivityAuthentication.SchemeName, BizConnect.PlatformTenant.API.Authentication.IamTenantActivityAuthentication.Configure);
builder.Services.AddScoped<BizConnect.PlatformTenant.Application.Abstractions.Security.ICallerAuthorization, BizConnect.PlatformTenant.API.Authentication.HttpContextCallerAuthorization>();
builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
var app = builder.Build();
if (args is ["system-seed"])
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.PlatformTenant.Infrastructure.Persistence.PlatformTenantDbContext>();
    using var seedScope = app.Services.CreateScope();
    await seedScope.ServiceProvider.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Seeding.PlatformTenantSeed>().SeedAsync(CancellationToken.None);
    await app.DisposeAsync();
    return;
}

if (args is ["personal-data", ..])
{
    using var scope = app.Services.CreateScope();
    Environment.ExitCode = await BizConnect.Protection.PersonalDataCommand.RunAsync(scope.ServiceProvider.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.PlatformTenantDbContext>(), args[1..], Console.Out, CancellationToken.None);
    return;
}

// Operator mode only: no listener, no caller-supplied claims, no hosted workers.
if (args.Contains("--sync-ai-entitlements", StringComparer.Ordinal))
{
    try
    {
        var cursor = app.Configuration["after-tenant"];
        Guid? after = string.IsNullOrEmpty(cursor) ? null : Guid.Parse(cursor);
        using var scope = app.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements.SynchronizeAiEntitlementsCommand(after, app.Configuration.GetValue("page-size", 50), app.Configuration.GetValue("max-pages", 10)), CancellationToken.None);
        Console.WriteLine($"AI_ENTITLEMENT_SYNC_{(result.Failed == 0 ? "OK" : "PARTIAL")} Sent={result.Sent} Failed={result.Failed} NextTenant={result.NextTenant?.ToString() ?? "DONE"}");
        if (result.Failed > 0)
            Environment.ExitCode = 1;
    }
    catch (Exception)
    {
        Console.Error.WriteLine("AI_ENTITLEMENT_SYNC_FAILED");
        Environment.ExitCode = 1;
    }

    await app.DisposeAsync();
    return;
}

app.UseExceptionHandler();
app.UseForwardedHeaders();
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
app.MapControllers();
app.MapGrpcService<BizConnect.PlatformTenant.API.GrpcServices.GrpcPlatformCapabilityService>();
app.MapGrpcService<BizConnect.PlatformTenant.API.GrpcServices.GrpcInsightsSyncService>();
app.MapPlatformTenantHealthChecks();
app.Run();
public partial class Program
{
}
