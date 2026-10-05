using System.Net;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class DeliveryOperationsTests(PostgreSqlFixture fixture)
{
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task RecoveryApi_RequiresSystemPlatformSuperAdminAndOnlyRetriesFailedRows()
    {
        await using var database=await fixture.CreateDatabaseAsync();var row=DeliveryArrange.Event(DateTimeOffset.UtcNow);row.Status=OutboxStatus.FAILED;
        var inbox=new InboxMessage{EventId=Guid.NewGuid(),EventType="unsupported",ProducerService="unregistered",PayloadVersion=1,Payload="{}",
            OccurredAt=DateTimeOffset.UtcNow,ReceivedAt=DateTimeOffset.UtcNow,Status=InboxStatus.FAILED};
        await using(var db=database.OpenContext()){db.AddRange(row,inbox);await db.SaveChangesAsync();}
        await using var api=new BillingApi(database);
        foreach(var lane in new[]{"outbox","inbox"})
        {
            var id=lane=="outbox"?row.EventId:inbox.EventId;var route="/api/billing/operations/"+lane+"/"+id+"/retry";
            foreach(var user in new string?[]{null,"aa-a","aa-b","bo","payer","custom","unit"})
            {
                using var client=api.Client(user);Assert.Equal(user is null?HttpStatusCode.Unauthorized:HttpStatusCode.Forbidden,(await client.PostAsync(route,null)).StatusCode);
            }
            using var sa=api.Client("sa");Assert.Equal(lane=="outbox"?HttpStatusCode.NoContent:HttpStatusCode.Conflict,(await sa.PostAsync(route,null)).StatusCode);
        }
        using var admin=api.Client("sa");
        await using(var db=database.OpenContext())
        {
            var poison=DeliveryArrange.Event(DateTimeOffset.UtcNow);poison.Status=OutboxStatus.FAILED;poison.Payload="[]";
            var unsupported=DeliveryArrange.Event(DateTimeOffset.UtcNow,"unsupported");unsupported.Status=OutboxStatus.FAILED;
            db.AddRange(poison,unsupported);await db.SaveChangesAsync();
            foreach(var failed in new[]{poison,unsupported})
            {
                var response=await admin.PostAsync("/api/billing/operations/outbox/"+failed.EventId+"/retry",null);
                Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
                Assert.DoesNotContain("Exception",await response.Content.ReadAsStringAsync());
            }
        }
        Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsync("/api/billing/operations/outbox/"+row.EventId+"/retry",null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await admin.PostAsync("/api/billing/operations/outbox/"+Guid.NewGuid()+"/retry",null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await admin.PostAsync("/api/billing/operations/inbox/"+Guid.NewGuid()+"/retry",null)).StatusCode);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task RecoverySwaggerAndRuntimeIdentityRemainFailClosedWithoutHeaderBypass()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var api=new BillingApi(database,false,"Development");using var client=api.Client(null);
        var text=await client.GetStringAsync("/swagger/v1/swagger.json");using var json=JsonDocument.Parse(text);
        foreach(var lane in new[]{"outbox","inbox"})
        {
            var definition=json.RootElement.GetProperty("paths").GetProperty("/api/billing/operations/"+lane+"/{eventId}/retry").GetProperty("post");
            Assert.True(definition.GetProperty("security").GetArrayLength()>0);
            var route="/api/billing/operations/"+lane+"/"+Guid.NewGuid()+"/retry";
            client.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsync(route,null)).StatusCode);
            client.DefaultRequestHeaders.Remove("X-Role");using var opaque=api.Client("unconfigured");
            Assert.Equal(HttpStatusCode.ServiceUnavailable,(await opaque.PostAsync(route,null)).StatusCode);
        }
        Assert.DoesNotContain("mark-published",text);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Readiness_TracksDatabaseAndEnabledBrokerWhileLivenessStaysIndependent()
    {
        await using var database=await fixture.CreateDatabaseAsync();
        await using(var api=new BillingApi(database)){using var client=api.Client(null);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health/ready")).StatusCode);}
        await using(var api=new BillingApi(database).WithWebHostBuilder(builder=>builder.ConfigureAppConfiguration((_,config)=>
            config.AddInMemoryCollection(new Dictionary<string,string?>{["Workers:Outbox:Enabled"]="true"}))))
        {using var client=api.CreateClient(new(){AllowAutoRedirect=false});Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
            Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.GetAsync("/health/ready")).StatusCode);}
        await using(var api=new WebApplicationFactory<Program>().WithWebHostBuilder(builder=>{
            builder.UseEnvironment("Testing");builder.UseSetting("ConnectionStrings:DefaultConnection","Host=127.0.0.1;Port=1;Database=billing_payment_db;Username=invalid;Password=invalid;Timeout=1");}))
        {using var client=api.CreateClient(new(){AllowAutoRedirect=false});Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
            Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.GetAsync("/health/ready")).StatusCode);}
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Workers_DefaultDisabledEnabledRunInvalidConfigAndGracefulStopAreSafe()
    {
        var probe=new ScheduleProbe();var services=new ServiceCollection();services.AddScoped<IReconciliationScheduler>(_=>probe);
        using var provider=services.BuildServiceProvider(new ServiceProviderOptions{ValidateScopes=true});var log=new SafeWorkerLog();
        var config=new ConfigurationBuilder().AddInMemoryCollection().Build();
        using(var disabled=new BillingDeliveryWorker("Reconciliation",provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await disabled.StartAsync(default);Assert.Equal(0,probe.Calls);await disabled.StopAsync(default);}
        config["Workers:Reconciliation:Enabled"]="true";config["Workers:Reconciliation:IntervalSeconds"]="60";config["Workers:Reconciliation:LookbackSeconds"]="3600";
        using(var enabled=new BillingDeliveryWorker("Reconciliation",provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await enabled.StartAsync(default);await probe.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3));Assert.Equal((60,3600),probe.Window);
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(2));await enabled.StopAsync(deadline.Token);}
        // Invalid settings and dependency failure are sanitized, then deferred; the process does not die.
        config["Workers:Reconciliation:IntervalSeconds"]="garbage";
        using(var invalid=new BillingDeliveryWorker("Reconciliation",provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await invalid.StartAsync(default);await invalid.StopAsync(default);}
        Assert.Contains(log.Messages,m=>m.Contains("INVALID_WORKER_CONFIGURATION"));
        config["Workers:Reconciliation:IntervalSeconds"]="60";probe.Throw=true;
        using(var failed=new BillingDeliveryWorker("Reconciliation",provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await failed.StartAsync(default);await failed.StopAsync(default);}
        Assert.Contains(log.Messages,m=>m.Contains("WORKER_DEPENDENCY_FAILURE"));Assert.DoesNotContain(log.Messages,m=>m.Contains("broker-password"));
        Assert.DoesNotContain(log.Messages,m=>m.Contains("Exception:"));
    }
    private sealed class ScheduleProbe:IReconciliationScheduler
    {
        public int Calls;public bool Throw;public (int,int) Window;public TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> RunAsync(int interval,int lookback,CancellationToken ct){Calls++;Window=(interval,lookback);Entered.TrySetResult();if(Throw)throw new InvalidOperationException("broker-password");return Task.FromResult(true);}
    }
    private sealed class SafeWorkerLog:ILogger<BillingDeliveryWorker>
    {
        public List<string> Messages {get;}=[];
        public IDisposable? BeginScope<TState>(TState state)where TState:notnull=>null;
        public bool IsEnabled(LogLevel level)=>true;
        public void Log<TState>(LogLevel level,EventId id,TState state,Exception? error,Func<TState,Exception?,string> format)=>Messages.Add(format(state,error));
    }
}
