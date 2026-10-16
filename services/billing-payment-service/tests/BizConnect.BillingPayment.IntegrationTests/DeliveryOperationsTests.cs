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
        var probe=new OutboxProbe();var services=new ServiceCollection();services.AddScoped<IOutboxStore>(_=>probe);
        services.AddSingleton<IEventTransport>(new ProbeTransport());services.AddSingleton(TimeProvider.System);services.AddScoped<OutboxPublisher>();
        using var provider=services.BuildServiceProvider(new ServiceProviderOptions{ValidateScopes=true});var log=new SafeWorkerLog();
        var config=new ConfigurationBuilder().AddInMemoryCollection().Build();
        using(var disabled=new BillingDeliveryWorker(provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await disabled.StartAsync(default);Assert.Equal(0,probe.Calls);await disabled.StopAsync(default);}
        config["Workers:Outbox:Enabled"]="true";config["Workers:Outbox:BatchSize"]="7";
        using(var enabled=new BillingDeliveryWorker(provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await enabled.StartAsync(default);await probe.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3));Assert.Equal(1,probe.Calls);
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(2));await enabled.StopAsync(deadline.Token);}
        // Invalid settings and dependency failure are sanitized, then deferred; the process does not die.
        config["Workers:Outbox:BatchSize"]="garbage";
        using(var invalid=new BillingDeliveryWorker(provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await invalid.StartAsync(default);await invalid.StopAsync(default);}
        Assert.Contains(log.Messages,m=>m.Contains("INVALID_WORKER_CONFIGURATION"));
        config["Workers:Outbox:BatchSize"]="7";probe.Throw=true;
        using(var failed=new BillingDeliveryWorker(provider.GetRequiredService<IServiceScopeFactory>(),config,TimeProvider.System,log))
        {await failed.StartAsync(default);await failed.StopAsync(default);}
        Assert.Contains(log.Messages,m=>m.Contains("WORKER_DEPENDENCY_FAILURE"));Assert.DoesNotContain(log.Messages,m=>m.Contains("broker-password"));
        Assert.DoesNotContain(log.Messages,m=>m.Contains("Exception:"));
    }
    private sealed class OutboxProbe:IOutboxStore
    {
        public int Calls;public bool Throw;public TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> ProcessNextAsync(DateTimeOffset now,Func<OutboxMessage,CancellationToken,Task> operation,CancellationToken ct)
        {Calls++;Entered.TrySetResult();if(Throw)throw new InvalidOperationException("broker-password");return Task.FromResult(false);}
    }
    private sealed class ProbeTransport:IEventTransport
    {
        public bool Configured=>true;
        public Task<bool> ReadyAsync(CancellationToken ct)=>Task.FromResult(true);
        public Task<PublishOutcome> PublishAsync(IntegrationEnvelope envelope,CancellationToken ct)=>Task.FromResult(PublishOutcome.Acknowledged);
    }
    private sealed class SafeWorkerLog:ILogger<BillingDeliveryWorker>
    {
        public List<string> Messages {get;}=[];
        public IDisposable? BeginScope<TState>(TState state)where TState:notnull=>null;
        public bool IsEnabled(LogLevel level)=>true;
        public void Log<TState>(LogLevel level,EventId id,TState state,Exception? error,Func<TState,Exception?,string> format)=>Messages.Add(format(state,error));
    }
}
