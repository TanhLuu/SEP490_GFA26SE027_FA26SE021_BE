using BizConnect.Persistence;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.Caching;
using BizConnect.Tenancy;
using BizConnect.CompanyMembership.Application;
using BizConnect.CompanyMembership.Infrastructure;
using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;
using MediatR;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi.Models;

if (args.Contains("system-seed", StringComparer.Ordinal) && args is not ["system-seed"])
    throw new InvalidOperationException("Run system-seed alone; it never starts an API or workers.");
var builder = WebApplication.CreateBuilder(args.Where(x => x != "--sync-ai-context" && x != "system-seed").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "company-membership-service");
// APIs accept document metadata, never binary uploads. Bound JSON intake before model binding.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1024 * 1024);
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" });
    options.OperationFilter<BearerOperationFilter>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BusinessErrors>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IBusinessActor, BusinessActor>();
builder.Services.AddScoped<BizConnect.CompanyMembership.API.Filters.KnowledgeUploadBudget>();
builder.Services.AddAuthentication("IAM").AddScheme<AuthenticationSchemeOptions, IamAuthentication>("IAM", _ =>
{
});
builder.Services.AddAuthorization();
builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.CompanyMembership.API.GrpcServices.GrpcFaultInterceptor>());
builder.Services.AddHealthChecks();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.CompanyMembership.API.Security.CommunityLookupAuthentication.SchemeName, BizConnect.CompanyMembership.API.Security.CommunityLookupAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.CompanyMembership.API.Security.B2BLookupAuthentication.SchemeName, BizConnect.CompanyMembership.API.Security.B2BLookupAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.CompanyMembership.API.Security.InsightsReadAuthentication.SchemeName, BizConnect.CompanyMembership.API.Security.InsightsReadAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(MembershipBenefitAuthentication.SchemeName, MembershipBenefitAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.CompanyMembership.API.Security.BillingActivityAuthentication.SchemeName, BizConnect.CompanyMembership.API.Security.BillingActivityAuthentication.Configure);
builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
builder.Services.AddPlatformStorageAuthentication("company-membership-service", "company.tenant-storage.manage");
// Platform's read-only calls (live usage, document catalog) carry their own scope, never the storage one.
builder.Services.AddPlatformServiceAuthentication(BizConnect.CompanyMembership.API.Controllers.InternalTenantUsageController.PlatformReadScheme,
    "company-membership-service", "company.tenant-usage.read");
var app = builder.Build();
if (args is ["system-seed"])
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.CompanyMembership.Infrastructure.Persistence.CompanyMembershipDbContext>();
    using var seedScope = app.Services.CreateScope();
    await seedScope.ServiceProvider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Persistence.Seeding.CompanyMembershipSeed>().SeedAsync(CancellationToken.None);
    await app.DisposeAsync();
    return;
}

if (args is ["personal-data", ..])
{
    using var scope = app.Services.CreateScope();
    Environment.ExitCode = await BizConnect.Protection.PersonalDataCommand.RunAsync(scope.ServiceProvider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Persistence.CompanyMembershipDbContext>(), args[1..], Console.Out, CancellationToken.None);
    return;
}

if (args is ["tenant-schemas", ..])
{
    Environment.ExitCode = await TenantSchemaHttp.RunCommandAsync(app.Services, args[1..], Console.Out, CancellationToken.None);
    return;
}

// Operator-only bootstrap/reconciliation mode. No HTTP export endpoint or end-user auth bypass.
if (args.Contains("--sync-ai-context", StringComparer.Ordinal))
{
    try
    {
        var tenant = Guid.Parse(app.Configuration["tenant"] ?? "");
        var page = app.Configuration.GetValue("page", 1);
        var size = app.Configuration.GetValue("page-size", 50);
        var maxPages = app.Configuration.GetValue("max-pages", 10);
        using var scope = app.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new SyncAiContextCommand(tenant, page, size, maxPages), CancellationToken.None);
        Console.WriteLine($"AI_SYNC_OK Sent={result.Sent} NextPage={result.NextPage?.ToString() ?? "DONE"}");
    }
    catch (BusinessException e)
    {
        Console.Error.WriteLine(e.Code);
        Environment.ExitCode = 1;
    }
    catch (Exception)
    {
        Console.Error.WriteLine("AI_SYNC_FAILED");
        Environment.ExitCode = 1;
    }

    await app.DisposeAsync();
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
// Association routes run in their association's storage (schema and row-level security). The administrator workspace
// names it in ?tenantId= (authorized per route); other calls resolve it through the store.
app.UseTenantDataScope("/api/association");
app.UseAuthorization();
app.UseBizConnectRedis();
app.MapControllers();
app.MapTenantStorage();
app.MapGrpcService<BizConnect.CompanyMembership.API.GrpcServices.GrpcCompanyMembershipContextService>();
app.MapGrpcService<BizConnect.CompanyMembership.API.GrpcServices.GrpcCompanyB2BDirectoryService>();
app.MapGrpcService<BizConnect.CompanyMembership.API.GrpcServices.GrpcInsightsSyncService>();
// Preserve /health liveness; readiness separately checks DB and the opt-in broker consumer.
app.MapHealthChecks("/health", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.Run();
public partial class Program
{
}
