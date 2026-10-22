using System.Net.Http.Headers;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.IntegrationTests;

// Opaque test handles are NOT JWTs. Replacement verifier exists only in this test assembly.
public sealed class BillingApi(TestDatabase database,bool controlledIdentity=true,string environment="Testing",bool seed=false,
    Dictionary<string,string?>? settings=null) : WebApplicationFactory<Program>
{
    public static readonly Guid TenantA=Guid.Parse("51050000-0000-0000-0000-000000001001");
    public static readonly Guid TenantB=Guid.Parse("51050000-0000-0000-0000-000000001002");
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Payments:Synchronization:Enabled", "false");
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:DefaultConnection",database.ConnectionString);
        builder.UseSetting("DevelopmentSeed:Enabled",seed.ToString());
        builder.ConfigureAppConfiguration((_,configuration)=>configuration.AddInMemoryCollection(
            new Dictionary<string,string?> { ["Payments:Synchronization:Enabled"]="false", ["TenantSchemas:Mode"]="Shared" }
                .Concat(settings ?? new Dictionary<string,string?>()).GroupBy(x=>x.Key).ToDictionary(x=>x.Key,x=>x.Last().Value)));
        if(controlledIdentity)builder.ConfigureServices(services =>
        {
            services.RemoveAll<BizConnect.BillingPayment.Application.Payments.ITenantActivityGuard>();
            services.AddSingleton<BizConnect.BillingPayment.Application.Payments.ITenantActivityGuard, BizConnect.BillingPayment.Testing.ActivePaymentActivity>();
            services.RemoveAll<IBillingIdentityVerifier>();
            services.AddSingleton<IBillingIdentityVerifier,TestIdentityVerifier>();
            services.RemoveAll<IBillingServiceIdentityVerifier>();
            services.AddSingleton<IBillingServiceIdentityVerifier,TestServiceIdentityVerifier>();
        });
    }
    public HttpClient Client(string? handle="aa-a")
    {
        var client=CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false });
        if(handle is not null)client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",handle);
        return client;
    }
}
public sealed class TestIdentityVerifier : IBillingIdentityVerifier
{
    public Task<BillingIdentity?> VerifyAsync(string bearer,CancellationToken ct)
    {
        BillingIdentity? identity=bearer switch
        {
            "aa-a"=>new(Guid.Parse("51050000-0000-0000-0000-000000000101"),"ASSOCIATION_ADMIN","SYSTEM","TENANT",BillingApi.TenantA),
            "aa-b"=>new(Guid.Parse("51050000-0000-0000-0000-000000000102"),"ASSOCIATION_ADMIN","SYSTEM","TENANT",BillingApi.TenantB),
            "sa"=>new(Guid.NewGuid(),"SUPER_ADMIN","SYSTEM","PLATFORM",null),
            "payer"=>new(Guid.NewGuid(),"BUSINESS_OWNER","SYSTEM","COMPANY",Guid.Parse("51050000-0000-0000-0000-000000006001")),
            "bo"=>new(Guid.NewGuid(),"BUSINESS_OWNER","SYSTEM","COMPANY",Guid.NewGuid()),
            "custom"=>new(Guid.NewGuid(),"CUSTOM_FINANCE","CUSTOM","TENANT",BillingApi.TenantA),
            _=>null
        };
        return Task.FromResult(identity);
    }
}
// Controlled service identities are available ONLY in the test assembly, never Development runtime.
public sealed class TestServiceIdentityVerifier : IBillingServiceIdentityVerifier
{
    public Task<BillingServiceIdentity?> VerifyAsync(string bearer, CancellationToken ct) => Task.FromResult<BillingServiceIdentity?>(bearer switch
    {
        "company-service" => new("company-membership-service", null, ["billing.membership-fee.create", "billing.membership-fee.read"]),
        "company-service-a" => new("company-membership-service", BillingApi.TenantA, ["billing.membership-fee.create", "billing.membership-fee.read"]),
        "other-service" => new("other-service", null),
        _ => null
    });
}
