using BizConnect.Persistence;
using BizConnect.Caching;
using BizConnect.Tenancy;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Infrastructure;
using BizConnect.B2BNetworking.API.Errors;
using BizConnect.B2BNetworking.API.Security;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;

if (args.Contains("system-seed", StringComparer.Ordinal) && args is not ["system-seed"])
    throw new InvalidOperationException("Run system-seed alone; it never starts an API or workers.");
var builder = WebApplication.CreateBuilder(args.Where(x => x != "system-seed").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "b2b-networking-service");

builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SchemaFilter<BizConnect.B2BNetworking.API.BusinessNeedSchemaFilter>();
    options.SchemaFilter<BizConnect.B2BNetworking.API.NetworkingSchemaFilter>();
    options.SchemaFilter<BizConnect.B2BNetworking.API.MessagingSchemaFilter>();
    options.SchemaFilter<BizConnect.B2BNetworking.API.MeetingSchemaFilter>();
    options.SchemaFilter<BizConnect.B2BNetworking.API.MatchingSchemaFilter>();
    options.OperationFilter<BizConnect.B2BNetworking.API.MatchingOperationFilter>();
    options.OperationFilter<BizConnect.B2BNetworking.API.PaginationOperationFilter>();
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "BizConnect B2B Networking Phases 1–8", Version = "v1" });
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
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddTrustedAuthentication();
builder.Services.AddHealthChecks();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.B2BNetworking.API.GrpcServices.GrpcFaultInterceptor>());
builder.Services.AddAuthentication().AddScheme<BizConnect.Auth.ServiceTokenAuthenticationOptions, BizConnect.Auth.ServiceTokenAuthentication>(BizConnect.B2BNetworking.API.Security.InsightsReadAuthentication.SchemeName, BizConnect.B2BNetworking.API.Security.InsightsReadAuthentication.Configure);
builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
builder.Services.AddBizConnectRedisBackplane(builder.Configuration, builder.Environment.EnvironmentName, "b2b-messages");
var app = builder.Build();
if (args is ["system-seed"])
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.B2BNetworking.Infrastructure.Persistence.B2BNetworkingDbContext>();
    using var seedScope = app.Services.CreateScope();
    await seedScope.ServiceProvider.GetRequiredService<BizConnect.B2BNetworking.Infrastructure.Persistence.Seeding.B2BNetworkingSeed>().SeedAsync(CancellationToken.None);
    await app.DisposeAsync();
    return;
}


app.Use(async (context, next) =>
{
    var supplied = context.Request.Headers["X-Correlation-Id"];
    context.TraceIdentifier = supplied.Count == 1 && Guid.TryParse(supplied[0], out var id) && id != Guid.Empty ? id.ToString("D") : Guid.NewGuid().ToString("D");
    context.Response.OnStarting(() =>
    {
        context.Response.Headers["X-Correlation-Id"] = context.TraceIdentifier;
        return Task.CompletedTask;
    });
    await next();
});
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
// Association routes run with row-level security scoped to their association.
app.UseTenantDataScope();
app.UseAuthorization();
app.UseBizConnectRedis();
app.MapGrpcService<BizConnect.B2BNetworking.API.GrpcServices.GrpcInsightsSyncService>();
app.MapControllers();
app.MapHub<BizConnect.B2BNetworking.Infrastructure.Messaging.B2BMessagesHub>("/hubs/b2b-messages",
    options => options.CloseOnAuthenticationExpiration = true);
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.Run();

public partial class Program { }

