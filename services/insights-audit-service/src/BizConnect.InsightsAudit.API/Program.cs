using BizConnect.Persistence;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Seeding;
using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.Http;
using BizConnect.InsightsAudit.API.Security;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
if (args.Contains("system-seed", StringComparer.Ordinal) && args is not ["system-seed"])
    throw new InvalidOperationException("Run system-seed alone; it never starts an API or workers.");
var builder=WebApplication.CreateBuilder(args.Where(x=>x!="--sync-insights" && x != "system-seed").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "insights-audit-service");
// Audit records keep the address of the person, not of the Gateway.
builder.Services.AddTrustedProxies(builder.Configuration, trustLoopback: true);
builder.WebHost.ConfigureKestrel(k=>k.Limits.MaxRequestBodySize=65536);
builder.Services.AddControllers().AddJsonOptions(o=>{o.JsonSerializerOptions.UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow;o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false));});builder.Services.AddEndpointsApiExplorer();builder.Services.AddSwaggerGen(o=>{
    o.AddSecurityDefinition("Bearer",new Microsoft.OpenApi.Models.OpenApiSecurityScheme{Type=Microsoft.OpenApi.Models.SecuritySchemeType.Http,Scheme="bearer",BearerFormat="JWT"});
    o.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement{{new Microsoft.OpenApi.Models.OpenApiSecurityScheme{Reference=new(){Type=Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,Id="Bearer"}},Array.Empty<string>()}});
});builder.Services.AddProblemDetails();
builder.Services.AddApplication();builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddTrustedAuthentication();
builder.Services.AddHealthChecks();
builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
var app=builder.Build();
if (args is ["system-seed"])
{
    await app.Services.InitializeOwnedDatabaseAsync<BizConnect.InsightsAudit.Infrastructure.Persistence.InsightsAuditDbContext>();
    using var seedScope = app.Services.CreateScope();
    await seedScope.ServiceProvider.GetRequiredService<BizConnect.InsightsAudit.Infrastructure.Persistence.Seeding.InsightsAuditSeedService>().SeedAsync(CancellationToken.None);
    await app.DisposeAsync();
    return;
}

app.UseForwardedHeaders();
if(args.Contains("database-migrate",StringComparer.Ordinal)) {
    using(var scope=app.Services.CreateScope()){
        await app.Services.InitializeOwnedDatabaseAsync<InsightsAuditDbContext>();
        await scope.ServiceProvider.GetRequiredService<InsightsAuditSeedService>().SeedAsync(CancellationToken.None);
    }
    await app.DisposeAsync();return;
}
// Operator-only reconciliation: no HTTP listener, public ingest or raw payload intake.
if(args.Contains("--sync-insights",StringComparer.Ordinal)){
    try{
        using var scope=app.Services.CreateScope();var cfg=app.Configuration;
        Guid? tenant=null;
        if(cfg["tenant"] is { } tenantText){
            ReportingRules.Require(Guid.TryParse(tenantText,out var parsed)&&parsed!=Guid.Empty,"INVALID_TENANT_SCOPE");
            tenant=Guid.Parse(tenantText);
        }
        var start=DateTimeOffset.Parse(cfg["start"]!,System.Globalization.CultureInfo.InvariantCulture);
        var end=DateTimeOffset.Parse(cfg["end"]!,System.Globalization.CultureInfo.InvariantCulture);
        var result=await scope.ServiceProvider.GetRequiredService<BizConnect.InsightsAudit.Infrastructure.External.OwnerProjectionSync>().RunAsync(cfg["source"]!,tenant,start,end,cfg.GetValue("max-pages",100),CancellationToken.None);
        Console.WriteLine($"INSIGHTS_SYNC_OK Snapshots={result.Snapshots} Evidence={result.Evidence}");
    }catch(InsightsFailure error){Console.Error.WriteLine(error.Code);Environment.ExitCode=1;}
    catch{Console.Error.WriteLine("INSIGHTS_SYNC_FAILED");Environment.ExitCode=1;}
    await app.DisposeAsync();return;
}
app.Use(async(context,next)=>{
    var incoming=context.Request.Headers["X-Correlation-Id"];
    context.TraceIdentifier=incoming.Count==1 && Guid.TryParse(incoming[0],out var id)&&id!=Guid.Empty?id.ToString("D"):Guid.NewGuid().ToString("D");
    context.Response.OnStarting(()=>{context.Response.Headers["X-Correlation-Id"]=context.TraceIdentifier;return Task.CompletedTask;});await next();
});
app.UseExceptionHandler(error=>error.Run(async context=>{
    var exception=context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var failure=exception as InsightsFailure;var status=failure is null ? 500 : InsightsHttpErrors.Status(failure.Kind);var code=failure?.Code??"INTERNAL_ERROR";
    await Results.Problem(statusCode:status,title:code,extensions:new Dictionary<string,object?>{{"code",code}}).ExecuteAsync(context);
}));
if(app.Environment.IsDevelopment()){app.UseSwagger();app.UseSwaggerUI();}
if(app.Configuration.GetValue<bool>("HttpsRedirection:Enabled"))app.UseHttpsRedirection();
app.UseAuthentication();
app.UseTenantDataScope();app.UseAuthorization();
app.UseBizConnectRedis();app.MapControllers();
app.MapHealthChecks("/health/live",new(){Predicate=_=>false});
app.MapHealthChecks("/health/ready",new(){Predicate=x=>x.Tags.Contains("ready")});
app.MapHealthChecks("/health");app.Run();
public partial class Program{}
