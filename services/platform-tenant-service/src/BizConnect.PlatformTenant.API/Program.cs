using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.Tenancy;
using BizConnect.Caching;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.API.ErrorHandling;
using BizConnect.PlatformTenant.Application;
using BizConnect.PlatformTenant.API.Extensions;
using BizConnect.PlatformTenant.Infrastructure;

var builder = WebApplication.CreateBuilder(args.Where(x => x != "--sync-ai-entitlements").ToArray());
builder.Services.AddBizConnectRedis();
BizConnect.Observability.ObservabilityExtensions.AddBizConnectObservability(builder, "platform-tenant-service");
builder.Services.AddAuditForwarding(builder.Configuration);
builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.PlatformTenant.API.GrpcServices.GrpcFaultInterceptor>());
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPlatformTenantAuthentication(builder.Configuration);
builder.Services.AddPlatformTenantSwagger();
builder.Services.AddPlatformTenantHealthChecks();
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, BizConnect.PlatformTenant.API.Authentication.CompanyQuotaAuthentication>(BizConnect.PlatformTenant.API.Authentication.CompanyQuotaAuthentication.SchemeName, _ =>
{
});
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, BizConnect.PlatformTenant.API.Authentication.CommunityLookupAuthentication>(BizConnect.PlatformTenant.API.Authentication.CommunityLookupAuthentication.SchemeName, _ =>
{
});
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, BizConnect.PlatformTenant.API.Authentication.B2BLookupAuthentication>(BizConnect.PlatformTenant.API.Authentication.B2BLookupAuthentication.SchemeName, _ =>
{
});
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, BizConnect.PlatformTenant.API.Security.InsightsReadAuthentication>("InsightsRead", _ =>
{
});
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, BizConnect.PlatformTenant.API.Authentication.BillingActivityAuthentication>("BillingActivity", _ =>
{
});
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, BizConnect.PlatformTenant.API.Authentication.IamTenantActivityAuthentication>("IamTenantActivity", _ =>
{
});
builder.Services.AddHttpClient<BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.ICompanySupportRelations, BizConnect.PlatformTenant.API.Integration.CompanySupportRelations>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.MaxResponseContentBufferSize = 1048576;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
builder.Services.AddHttpClient<BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationDocumentCatalog, BizConnect.PlatformTenant.API.Integration.AssociationDocumentCatalogClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.MaxResponseContentBufferSize = 262144;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
builder.Services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
var app = builder.Build();
// Explicit cutover only; normal startup never copies files or applies schema changes.
if (args.Length == 2 && args[0] == "private-files" && args[1] is "copy" or "verify")
{
    async Task RunFileCutover(CancellationToken ct)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var cutover = scope.ServiceProvider.GetRequiredService<BizConnect.Storage.PrivateFileCutover<BizConnect.PlatformTenant.Infrastructure.Persistence.PlatformTenantDbContext>>();
        var count = args[1] == "copy" ? await cutover.CopyAsync(ct) : await cutover.VerifyAsync(ct);
        Console.WriteLine($"Private files {args[1]}: {count} verified objects.");
    }

    using (BizConnect.Tenancy.TenantData.ForSystem())
        await RunFileCutover(CancellationToken.None);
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
