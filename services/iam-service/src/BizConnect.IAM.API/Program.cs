using BizConnect.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.IAM.Application;
using BizConnect.IAM.Infrastructure;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.API.Middleware;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;

if (args.Contains("--bootstrap-super-admin", StringComparer.Ordinal))
{
    if (args.Length == 2 && args[1] == "--help")
    {
        Console.WriteLine("Run --bootstrap-super-admin alone. Configure BootstrapSuperAdmin:Enabled, Email, DisplayName and InitialPassword through a secret provider. No API or worker is started.");
        return;
    }
    if (args.Length != 1)
    {
        Console.Error.WriteLine("Bootstrap accepts no additional arguments. Supply credentials through a secret provider, never command-line arguments.");
        Environment.ExitCode = 2;
        return;
    }
}
var bootstrapCommand = args is ["--bootstrap-super-admin"];
var mfaResetEmail = args is [BizConnect.IAM.API.Administration.SuperAdminMfaResetCommand.Name, var superAdminEmail] ? superAdminEmail : null;
if (mfaResetEmail is null && args.Contains(BizConnect.IAM.API.Administration.SuperAdminMfaResetCommand.Name, StringComparer.Ordinal))
{
    Console.Error.WriteLine("Run --reset-super-admin-mfa with exactly one argument: the email of the Super Admin account.");
    Environment.ExitCode = 2;
    return;
}
if (args.Contains("system-seed", StringComparer.Ordinal) && args is not ["system-seed"])
    throw new InvalidOperationException("Run system-seed alone; it never starts an API or workers.");
var builder = WebApplication.CreateBuilder(bootstrapCommand || mfaResetEmail is not null ? Array.Empty<string>() : args.Where(x => x != "system-seed").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "iam-service");

builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.IAM.API.GrpcServices.GrpcFaultInterceptor>());

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    })
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(new ProblemDetails
        {
            Status = 400, Title = "Invalid request.",
            Extensions = { ["code"] = "VALIDATION_ERROR", ["traceId"] = context.HttpContext.TraceIdentifier,
                ["correlationId"] = context.HttpContext.Items["correlationId"] }
        }));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    { Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" });
    options.OperationFilter<BearerOperationFilter>();
    options.OperationFilter<AuthenticationOperationFilter>();
    options.OperationFilter<AuthorizationOperationFilter>();
    options.OperationFilter<AdministrationOperationFilter>();
});
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.Items["correlationId"];
});
builder.Services.AddOperationalSecurity(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<BizConnect.IAM.Application.Abstractions.ICurrentAccount, CurrentAccount>();
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddSingleton<Microsoft.Extensions.Options.IConfigureOptions<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>, ConfigureBearer>();
builder.Services.AddScoped<SessionBearerEvents>();
builder.Services.AddAuthorization();
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(PlatformServiceAuthentication.SchemeName, PlatformServiceAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(PlatformSupportRecipientsAuthentication.SchemeName, PlatformSupportRecipientsAuthentication.Configure);
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(CompanyServiceAuthentication.SchemeName, CompanyServiceAuthentication.Configure);
builder.Services.AddOptions<AuthRateLimitOptions>().Bind(builder.Configuration.GetSection("AuthRateLimit"))
    .Validate(x => x.PermitLimit > 0 && x.PermitLimit <= 10000 && x.WindowSeconds > 0 && x.WindowSeconds <= 3600,
        "Auth rate limit configuration is invalid.").ValidateOnStart();
builder.Services.AddOptions<AuthenticationRateOptions>().Bind(builder.Configuration.GetSection("AuthenticationRateLimit"))
    .Validate(x => x.LoginPermitLimit > 0 && x.LoginPermitLimit <= 10000 && x.RefreshPermitLimit > 0 && x.RefreshPermitLimit <= 10000
        && x.WindowSeconds > 0 && x.WindowSeconds <= 3600, "Authentication rate configuration is invalid.").ValidateOnStart();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy<string, AuthRateLimitPolicy>("iam-public");
    options.AddPolicy<string, LoginRatePolicy>("iam-login");
    options.AddPolicy<string, RefreshRatePolicy>("iam-refresh");
    options.AddPolicy<string, MfaRateLimitPolicy>("iam-mfa");
});
builder.Services.AddOptions<MfaRateLimitOptions>().Bind(builder.Configuration.GetSection("MfaRateLimit"))
    .Validate(x => x.PermitLimit > 0 && x.PermitLimit <= 10000 && x.WindowSeconds > 0 && x.WindowSeconds <= 3600,
        "MFA rate configuration is invalid.").ValidateOnStart();


builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.IAM.API.Extensions.B2BLookupAuthentication.SchemeName, BizConnect.IAM.API.Extensions.B2BLookupAuthentication.Configure);

builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.IAM.API.Security.InsightsReadAuthentication.SchemeName, BizConnect.IAM.API.Security.InsightsReadAuthentication.Configure);

builder.Services.AddSingleton<RedisRateSelector>(sp => context =>
{
    var policy = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName;
    var caller = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var auth = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthenticationRateOptions>>().Value;
    var general = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthRateLimitOptions>>().Value;
    var mfa = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MfaRateLimitOptions>>().Value;
    return policy switch {
        "iam-login" => new(policy, caller, auth.LoginPermitLimit, auth.WindowSeconds),
        "iam-refresh" => new(policy, caller, auth.RefreshPermitLimit, auth.WindowSeconds),
        "iam-public" => new(policy, caller, general.PermitLimit, general.WindowSeconds),
        "iam-mfa" => new(policy, caller, mfa.PermitLimit, mfa.WindowSeconds), _ => null };
});
var app = builder.Build();
if (args is ["system-seed"])
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.IAM.Infrastructure.Persistence.IAMDbContext>();
    using var seedScope = app.Services.CreateScope();
    await seedScope.ServiceProvider.GetRequiredService<BizConnect.IAM.Application.Abstractions.IAuthorizationSeeder>().SeedAsync(CancellationToken.None);
    await app.DisposeAsync();
    return;
}


if (args is ["personal-data", ..])
{
    using var scope = app.Services.CreateScope();
    Environment.ExitCode = await BizConnect.Protection.PersonalDataCommand.RunAsync(
        scope.ServiceProvider.GetRequiredService<BizConnect.IAM.Infrastructure.Persistence.IAMDbContext>(), args[1..], Console.Out, CancellationToken.None);
    return;
}
if (mfaResetEmail is not null)
{
    Environment.ExitCode = await BizConnect.IAM.API.Administration.SuperAdminMfaResetCommand.RunAsync(app.Services, mfaResetEmail);
    await app.DisposeAsync();
    return;
}
if (bootstrapCommand)
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.IAM.Infrastructure.Persistence.IAMDbContext>();
    Environment.ExitCode = await BizConnect.IAM.API.Administration.SuperAdminBootstrapCommand.RunAsync(app.Services);
    await app.DisposeAsync();
    return;
}

app.UseForwardedHeaders();
app.UseMiddleware<RequestSecurityMiddleware>();
app.UseMiddleware<IamExceptionMiddleware>();
app.UseStatusCodePages();
app.UseRouting();
app.UseCors("iam");
app.UseBizConnectRedis();
app.UseRateLimiter();
app.UseAuthentication();
app.UseTenantDataScope();
app.UseAuthorization();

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

app.MapControllers();
app.MapGrpcService<BizConnect.IAM.API.GrpcServices.GrpcAccountService>();
app.MapGrpcService<BizConnect.IAM.API.GrpcServices.GrpcTenantAccessService>();
app.MapGrpcService<BizConnect.IAM.API.GrpcServices.GrpcCompanyAccessService>();
app.MapGrpcService<BizConnect.IAM.API.GrpcServices.GrpcInsightsSyncService>();
app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
app.Run();

public partial class Program { }
