using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class ConfigurationWorkflowTests(PostgreSqlFixture fixture)
{
    private static string Rules=>"/api/billing/charge-rules";
    private static string Configurations=>"/api/billing/tenant-payment-configurations";
    private static string Scoped(string path,Guid? tenant=null)=>path+"?tenantId="+(tenant ?? BillingApi.TenantA);
    private static object RuleInput(Guid source,string type="MEMBERSHIP_FEE",decimal amount=1000m,DateTimeOffset? from=null,DateTimeOffset? to=null,Guid? tenant=null) =>
        new { tenantId=tenant ?? BillingApi.TenantA,sourceRefId=source,chargeType=type,amount,billingCycle="ONE_TIME",
            effectiveFrom=from ?? DateTimeOffset.UtcNow.AddDays(10),effectiveTo=to };
    private static object ConfigurationInput(Guid? tenant=null,Guid? channel=null,string destination="MERCHANT_ACCOUNT",string verification="WEBHOOK",string? reference="secret://tests/never-return-pointer") =>
        new { tenantId=tenant ?? BillingApi.TenantA,paymentChannelId=channel ?? BillingTestData.ChannelId,destinationType=destination,
            destinationReference="dev-merchant-reference",secretReference=reference,verificationMethod=verification };
    private static async Task<JsonElement> Body(HttpResponseMessage response,HttpStatusCode expected)
    {
        var text=await response.Content.ReadAsStringAsync();Assert.True(response.StatusCode==expected,$"Expected {expected}, received {response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }
    private static async Task Seed(TestDatabase database)
    {
        await using var db=database.OpenContext();await new BillingTestData(db).SeedAsync(true,true,default);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task DevelopmentSeed_IsGatedDeterministicConcurrentAndNonDestructive()
    {
        await using var database=await fixture.CreateDatabaseAsync();
        await using(var db=database.OpenContext())
        {
            var seeder=new BillingTestData(db);
            await seeder.SeedAsync(false,true,default);await seeder.SeedAsync(true,false,default);
            // The migration owns the canonical PayOS channel even when demo seeding is disabled.
            Assert.Equal(BillingTestData.ChannelId,(await db.PaymentChannels.SingleAsync()).PaymentChannelId);
            Assert.Empty(await db.ChargeRules.ToArrayAsync());
            Assert.Empty(await db.TenantPaymentConfigurations.ToArrayAsync());
            await seeder.SeedAsync(true,true,default);await seeder.SeedAsync(true,true,default);
            Assert.Equal(BillingTestData.ChannelId,(await db.PaymentChannels.SingleAsync()).PaymentChannelId);
            Assert.Equal(2,await db.ChargeRules.CountAsync());Assert.Equal(1,await db.TenantPaymentConfigurations.CountAsync());
            var channel=await db.PaymentChannels.SingleAsync();channel.DisplayName="Admin-edited";channel.Status=ActiveStatus.INACTIVE;
            var rule=await db.ChargeRules.SingleAsync(x=>x.ChargeRuleId==BillingTestData.MembershipRuleId);rule.Amount=777000m;
            var config=await db.TenantPaymentConfigurations.SingleAsync();config.DestinationReference="admin-edited-merchant";config.SecretReference=null;
            await db.SaveChangesAsync();
        }
        async Task Again(){await using var db=database.OpenContext();await new BillingTestData(db).SeedAsync(true,true,default);}
        await Task.WhenAll(Again(),Again());
        await using(var db=database.OpenContext())
        {
            Assert.Equal(1,await db.PaymentChannels.CountAsync());Assert.Equal(2,await db.ChargeRules.CountAsync());Assert.Equal(1,await db.TenantPaymentConfigurations.CountAsync());
            Assert.Equal("Admin-edited",(await db.PaymentChannels.SingleAsync()).DisplayName);
            Assert.Equal(ActiveStatus.INACTIVE,(await db.PaymentChannels.SingleAsync()).Status);
            Assert.Equal(777000m,(await db.ChargeRules.SingleAsync(x=>x.ChargeRuleId==BillingTestData.MembershipRuleId)).Amount);
            Assert.Null((await db.TenantPaymentConfigurations.SingleAsync()).SecretReference);Assert.Equal(0,await db.Invoices.CountAsync());
            Assert.False(db.Database.HasPendingModelChanges());Assert.Equal(db.Database.GetMigrations(),await db.Database.GetAppliedMigrationsAsync());
        }
        await using var empty=await fixture.CreateDatabaseAsync();
        await using(var production=new BillingApi(empty,environment:"Production",seed:true))
        {
            using var client=production.Client();Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/billing/payment-channels")).StatusCode);
        }
        await using(var development=new BillingApi(empty,environment:"Development",seed:false))
        {
            using var client=development.Client();Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/billing/payment-channels")).StatusCode);
        }
        await using(var development=new BillingApi(empty,environment:"Development",seed:true))
        {
            using var client=development.Client();await Body(await client.GetAsync("/api/billing/payment-channels"),HttpStatusCode.OK);
        }
        await using var inspect=empty.OpenContext();Assert.Equal(1,await inspect.PaymentChannels.CountAsync());Assert.Equal(0,await inspect.ChargeRules.CountAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ChargeRules_ValidateFilterHistoryAndConcurrentOverlap()
    {
        await using var database=await fixture.CreateDatabaseAsync();await Seed(database);
        await using var api=new BillingApi(database);using var client=api.Client();var source=Guid.NewGuid();var from=DateTimeOffset.UtcNow.AddDays(10);
        var created=await Body(await client.PostAsJsonAsync(Rules,RuleInput(source,from:from,to:from.AddDays(10))),HttpStatusCode.Created);
        var id=created.GetProperty("chargeRuleId").GetGuid();
        await Body(await client.PostAsJsonAsync(Rules,RuleInput(Guid.NewGuid(),"EVENT_FEE")),HttpStatusCode.Created);
        foreach(var body in new[]{RuleInput(Guid.NewGuid(),"PLATFORM_SUBSCRIPTION"),RuleInput(Guid.NewGuid(),amount:0),RuleInput(Guid.NewGuid(),amount:-1),
            RuleInput(Guid.NewGuid(),from:from,to:from),RuleInput(Guid.Empty),RuleInput(Guid.NewGuid(),from:default(DateTimeOffset)),RuleInput(Guid.NewGuid(),amount:1.001m)})
            await Body(await client.PostAsJsonAsync(Rules,body),HttpStatusCode.BadRequest);
        await Body(await client.PostAsJsonAsync(Rules,RuleInput(source,from:from.AddDays(1))),HttpStatusCode.Conflict);
        var page=await Body(await client.GetAsync(Scoped(Rules)+"&chargeType=MEMBERSHIP_FEE&sourceRefId="+source+"&status=ACTIVE&effectiveAt="+Uri.EscapeDataString(from.AddDays(1).ToString("O"))),HttpStatusCode.OK);
        Assert.Equal(1,page.GetProperty("total").GetInt32());
        await Body(await client.GetAsync(Scoped(Rules+"/"+id)),HttpStatusCode.OK);
        await Body(await client.PutAsJsonAsync(Scoped(Rules+"/"+id),new { amount=1200m,effectiveTo=from.AddDays(10) }),HttpStatusCode.OK);
        await Body(await client.PostAsync(Scoped(Rules+"/"+id+"/deactivate"),null),HttpStatusCode.OK);
        await Body(await client.PostAsJsonAsync(Rules,RuleInput(source,from:from)),HttpStatusCode.Created);
        await Body(await client.PostAsync(Scoped(Rules+"/"+id+"/activate"),null),HttpStatusCode.Conflict);
        await Body(await client.GetAsync(Scoped(Rules)+"&pageSize=101"),HttpStatusCode.BadRequest);
        await Body(await client.PutAsJsonAsync(Scoped(Rules+"/"+BillingTestData.MembershipRuleId),new { amount=501000m }),HttpStatusCode.Conflict);
        var raceSource=Guid.NewGuid();
        var race=await Task.WhenAll(client.PostAsJsonAsync(Rules,RuleInput(raceSource)),client.PostAsJsonAsync(Rules,RuleInput(raceSource)));
        Assert.Equal(1,race.Count(x=>x.StatusCode==HttpStatusCode.Created));Assert.Equal(1,race.Count(x=>x.StatusCode==HttpStatusCode.Conflict));
        await using var db=database.OpenContext();Assert.Equal(1,await db.ChargeRules.CountAsync(x=>x.SourceRefId==raceSource));
        using var second=api.Client("aa-b");
        await Body(await second.PostAsJsonAsync(Rules,RuleInput(source,tenant:BillingApi.TenantB)),HttpStatusCode.Created);
        var own=await Body(await client.GetAsync(Scoped(Rules)+"&sourceRefId="+source),HttpStatusCode.OK);
        Assert.All(own.GetProperty("items").EnumerateArray(),x=>Assert.Equal(BillingApi.TenantA,x.GetProperty("tenantId").GetGuid()));
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task TenantConfigurations_ValidateSafeMetadataAndAtomicDefaults()
    {
        await using var database=await fixture.CreateDatabaseAsync();await Seed(database);
        // Readiness decrypts/validates locally; these are controlled test-only credentials, no provider I/O.
        await using var api=new BillingApi(database,settings:new Dictionary<string,string?>{
            ["PayOS:ReturnUrl"]="https://example.invalid/return",["PayOS:CancelUrl"]="https://example.invalid/cancel",
            ["PayOSCredentials:test:Reference"]="secret://tests/never-return-pointer",
            ["PayOSCredentials:test:TenantId"]=BillingApi.TenantA.ToString("D"),["PayOSCredentials:test:ClientId"]="dev-merchant-reference",
            ["PayOSCredentials:test:ApiKey"]="fixture-api",["PayOSCredentials:test:ChecksumKey"]="fixture-checksum"
        });using var client=api.Client();
        var first=await Body(await client.PostAsJsonAsync(Configurations,ConfigurationInput()),HttpStatusCode.Created);
        var id=first.GetProperty("tenantPaymentConfigurationId").GetGuid();
        Assert.True(first.GetProperty("secretReferenceConfigured").GetBoolean());Assert.False(first.GetProperty("isDefault").GetBoolean());
        Assert.Equal("INACTIVE",first.GetProperty("status").GetString());Assert.DoesNotContain("never-return-pointer",first.ToString());
        foreach(var body in new[]{ConfigurationInput(channel:Guid.NewGuid()),ConfigurationInput(destination:"BANK_ACCOUNT"),ConfigurationInput(destination:"MANUAL_REFERENCE"),
            ConfigurationInput(verification:"MANUAL"),ConfigurationInput(verification:"UNKNOWN"),ConfigurationInput(reference:"not-a-secret-reference")})
            await Body(await client.PostAsJsonAsync(Configurations,body),HttpStatusCode.BadRequest);
        var second=await Body(await client.PostAsJsonAsync(Configurations,ConfigurationInput(verification:"PROVIDER_API")),HttpStatusCode.Created);
        var secondId=second.GetProperty("tenantPaymentConfigurationId").GetGuid();
        await Body(await client.PostAsync(Scoped(Configurations+"/"+id+"/default"),null),HttpStatusCode.Conflict);
        foreach(var target in new[]{id,secondId})await Body(await client.PostAsync(Scoped(Configurations+"/"+target+"/activate"),null),HttpStatusCode.OK);
        await Body(await client.PostAsync(Scoped(Configurations+"/"+id+"/default"),null),HttpStatusCode.OK);
        await Body(await client.PostAsync(Scoped(Configurations+"/"+secondId+"/default"),null),HttpStatusCode.OK);
        await Body(await client.PutAsJsonAsync(Scoped(Configurations+"/"+id),new {destinationReference="updated-merchant",verificationMethod="PROVIDER_API"}),HttpStatusCode.OK);
        var fresh=await Body(await client.GetAsync(Scoped(Configurations+"/"+id)),HttpStatusCode.OK);Assert.True(fresh.GetProperty("secretReferenceConfigured").GetBoolean());
        await Body(await client.PutAsJsonAsync(Scoped(Configurations+"/"+id),new {destinationReference="updated-merchant",verificationMethod="WEBHOOK",clearSecretReference=true}),HttpStatusCode.OK);
        fresh=await Body(await client.GetAsync(Scoped(Configurations+"/"+id)),HttpStatusCode.OK);Assert.False(fresh.GetProperty("secretReferenceConfigured").GetBoolean());
        await Body(await client.PostAsync(Scoped(Configurations+"/"+id+"/default"),null),HttpStatusCode.UnprocessableEntity);
        await Body(await client.PutAsJsonAsync(Scoped(Configurations+"/"+id),new {destinationReference="dev-merchant-reference",verificationMethod="WEBHOOK",secretReference="secret://tests/never-return-pointer"}),HttpStatusCode.OK);
        await Body(await client.PutAsJsonAsync(Scoped(Configurations+"/"+id),new {destinationReference="""{"secretKey":"fake-marker"}""",verificationMethod="WEBHOOK"}),HttpStatusCode.BadRequest);
        var race=await Task.WhenAll(client.PostAsync(Scoped(Configurations+"/"+id+"/default"),null),client.PostAsync(Scoped(Configurations+"/"+secondId+"/default"),null));
        Assert.All(race,x=>Assert.Equal(HttpStatusCode.OK,x.StatusCode));
        await using(var db=database.OpenContext())Assert.Equal(1,await db.TenantPaymentConfigurations.CountAsync(x=>x.TenantId==BillingApi.TenantA && x.Status==ActiveStatus.ACTIVE && x.IsDefault));
        await Body(await client.PostAsync(Scoped(Configurations+"/"+id+"/default"),null),HttpStatusCode.OK);
        var interceptor=new FailSecondSave();
        var options=new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(interceptor).Options;
        await using(var failing=new BillingPaymentDbContext(options))
        {
            var actor=new BillingActor();actor.SetVerifiedIdentity(new(Guid.NewGuid(),"ASSOCIATION_ADMIN","SYSTEM","TENANT",BillingApi.TenantA));
            var service=new BillingConfigurationService(new BillingConfigurationStore(failing),actor,TimeProvider.System);
            await Assert.ThrowsAsync<InvalidOperationException>(()=>service.DefaultAsync(BillingApi.TenantA,secondId,default));
        }
        await using(var db=database.OpenContext())
        {
            var actual=await db.TenantPaymentConfigurations.SingleAsync(x=>x.TenantId==BillingApi.TenantA && x.Status==ActiveStatus.ACTIVE && x.IsDefault);
            Assert.Equal(id,actual.TenantPaymentConfigurationId);
            Assert.Equal("secret://tests/never-return-pointer",(await db.TenantPaymentConfigurations.SingleAsync(x=>x.TenantPaymentConfigurationId==id)).SecretReference);
        }
        await Body(await client.PostAsync(Scoped(Configurations+"/"+id+"/deactivate"),null),HttpStatusCode.OK);
        var inactive=await Body(await client.GetAsync(Scoped(Configurations+"/"+id)),HttpStatusCode.OK);Assert.False(inactive.GetProperty("isDefault").GetBoolean());
        var list=await Body(await client.GetAsync(Scoped(Configurations)),HttpStatusCode.OK);
        Assert.DoesNotContain("secretReference\"",list.ToString());Assert.DoesNotContain("never-return-pointer",list.ToString());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task Authorization_FailsClosedScopesResourcesAndRejectsMassAssignment()
    {
        await using var database=await fixture.CreateDatabaseAsync();await Seed(database);
        await using var api=new BillingApi(database);
        using(var anonymous=api.Client(null))
        {
            anonymous.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");anonymous.DefaultRequestHeaders.Add("X-Tenant-Id",BillingApi.TenantA.ToString());
            await Body(await anonymous.GetAsync("/api/billing/payment-channels"),HttpStatusCode.Unauthorized);
        }
        foreach(var handle in new[]{"bo","custom","sa"})
        {
            using var client=api.Client(handle);
            await Body(await client.GetAsync(Scoped(Rules)),HttpStatusCode.Forbidden);
            await Body(await client.GetAsync(Scoped(Configurations)),HttpStatusCode.Forbidden);
            await Body(await client.PostAsJsonAsync(Rules,RuleInput(Guid.NewGuid())),HttpStatusCode.Forbidden);
        }
        using(var sa=api.Client("sa"))await Body(await sa.GetAsync("/api/billing/payment-channels"),HttpStatusCode.OK);
        using(var invalid=api.Client("invalid"))await Body(await invalid.GetAsync("/api/billing/payment-channels"),HttpStatusCode.Unauthorized);
        using(var aa=api.Client())
        {
            await Body(await aa.GetAsync(Scoped(Rules,BillingApi.TenantB)),HttpStatusCode.Forbidden);
            await Body(await aa.PostAsJsonAsync(Configurations,ConfigurationInput(tenant:BillingApi.TenantB)),HttpStatusCode.Forbidden);
            using var other=api.Client("aa-b");
            var foreign=await Body(await other.PostAsJsonAsync(Configurations,ConfigurationInput(tenant:BillingApi.TenantB)),HttpStatusCode.Created);
            var id=foreign.GetProperty("tenantPaymentConfigurationId").GetGuid();
            await Body(await aa.GetAsync(Scoped(Configurations+"/"+id)),HttpStatusCode.NotFound);
            await Body(await aa.PostAsync(Scoped(Configurations+"/"+id+"/activate"),null),HttpStatusCode.NotFound);
            await Body(await aa.PostAsJsonAsync(Configurations,new {tenantId=BillingApi.TenantA,paymentChannelId=BillingTestData.ChannelId,destinationType="MERCHANT_ACCOUNT",destinationReference="merchant",verificationMethod="WEBHOOK",secretKey="fake-mass-assignment-marker"}),HttpStatusCode.BadRequest);
            await Body(await aa.PostAsJsonAsync(Rules,new {tenantId=BillingApi.TenantA,sourceRefId=Guid.NewGuid(),chargeType="MEMBERSHIP_FEE",amount=10,billingCycle="ONE_TIME",effectiveFrom=DateTimeOffset.UtcNow,status="ACTIVE"}),HttpStatusCode.BadRequest);
        }
        await using var runtime=new BillingApi(database,controlledIdentity:false);using var unconfigured=runtime.Client("opaque-do-not-return");
        var fail=await Body(await unconfigured.GetAsync(Scoped(Rules)),HttpStatusCode.ServiceUnavailable);
        Assert.Equal("TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED",fail.GetProperty("code").GetString());Assert.DoesNotContain("opaque-do-not-return",fail.ToString());
        Assert.Equal(HttpStatusCode.OK,(await unconfigured.GetAsync("/health")).StatusCode);
    }

    private sealed class FailSecondSave : SaveChangesInterceptor
    {
        private int count;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData,int result,CancellationToken ct=default)
        { if(++count==2)throw new InvalidOperationException("Controlled after-SQL fixture failure");return ValueTask.FromResult(result); }
    }
}
