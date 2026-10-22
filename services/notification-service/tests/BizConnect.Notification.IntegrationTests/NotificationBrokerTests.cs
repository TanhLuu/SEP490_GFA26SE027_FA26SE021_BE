using System.Diagnostics;
using System.Text.Json;
using BizConnect.Notification.API.Broker;
using BizConnect.Notification.Application;
using BizConnect.Notification.Application.InApp;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Infrastructure;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

/// <summary>Only the explicitly labeled disposable broker/database supplied by the N8 test runner are allowed.</summary>
public sealed class NotificationBrokerTests : IAsyncLifetime
{
    public sealed class IsolatedBrokerFactAttribute : FactAttribute
    {
        public IsolatedBrokerFactAttribute()
        {
            if(Environment.GetEnvironmentVariable("N8_TEST_ISOLATED")!="true")
                Skip="Requires the authorized disposable PostgreSQL/RabbitMQ fixture; run deploy/ci/run_notification_broker_tests.py --authorized.";
        }
    }
    private readonly PostgresFixture db = new();
    private readonly string container = Environment.GetEnvironmentVariable("N8_TEST_BROKER_CONTAINER") ?? "";
    private static string Env(string key) => Environment.GetEnvironmentVariable("N8_TEST_"+key) ?? throw new InvalidOperationException("Isolated N8 fixture required.");
    public async Task InitializeAsync()
    {
        Assert.Equal("true",Environment.GetEnvironmentVariable("N8_TEST_ISOLATED"));
        Assert.StartsWith("bizconnect-g4-notification-tests-",container);
        await db.InitializeAsync();
    }
    public Task DisposeAsync()=>db.DisposeAsync();
    private IConfiguration Config(string role="notification") => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
        ["ConnectionStrings:DefaultConnection"]=db.ConnectionString,["TenantSchemas:Mode"]="Isolated",
        ["NotificationBroker:Enabled"]="true",["RabbitMQ:HostName"]="127.0.0.1",["RabbitMQ:Port"]=Env("PORT"),
        ["RabbitMQ:VirtualHost"]="bizconnect",["RabbitMQ:TlsEnabled"]="false",["RabbitMQ:UserName"]=Env(role.ToUpperInvariant()+"_USER"),
        ["RabbitMQ:Password"]=Env(role.ToUpperInvariant()+"_PASSWORD"),
        ["NotificationBroker:Publishers:company-membership-service"]=Env("COMPANY_USER"),
        ["NotificationBroker:Publishers:community-event-service"]=Env("COMMUNITY_USER") }).Build();

    private sealed class PushOff : IFcmRuntimeConfigurationSource
    {
        public Task<FcmConfigurationView> GetStateAsync(CancellationToken ct)=>Task.FromResult(new FcmConfigurationView(false,false,"NONE",null,null,false,null,null));
        public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct)=>throw new InvalidOperationException("No external push in this fixture.");
    }
    private sealed class NoPush : IInAppNotificationPublisher
    { public Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created,CancellationToken ct)=>Task.CompletedTask; }

    [IsolatedBrokerFact]
    public async Task Durable_broker_redelivery_is_idempotent_and_keeps_association_notifications_in_their_own_schema()
    {
        var builder=Host.CreateApplicationBuilder(new HostApplicationBuilderSettings {EnvironmentName="Testing"});
        var config=Config();builder.Configuration.AddConfiguration(config);builder.Logging.ClearProviders();
        builder.Services.AddApplication();builder.Services.AddInfrastructure(config);builder.Services.AddBizConnectRedis();
        builder.Services.RemoveAll<IFcmRuntimeConfigurationSource>();builder.Services.AddSingleton<IFcmRuntimeConfigurationSource,PushOff>();
        builder.Services.AddSingleton<IInAppNotificationPublisher,NoPush>();
        using var host=builder.Build();
        var provisioner=host.Services.GetRequiredService<TenantSchemaProvisioner>();
        var a=Guid.NewGuid();var b=Guid.NewGuid();var ownerA=Guid.NewGuid();var ownerB=Guid.NewGuid();
        Assert.Equal("READY",(await provisioner.EnsureAsync(a,default)).Status);
        Assert.Equal("READY",(await provisioner.EnsureAsync(b,default)).Status);
        var factory=host.Services.GetRequiredService<IServiceScopeFactory>();
        var environment=host.Services.GetRequiredService<IHostEnvironment>();
        using var worker=new NotificationBrokerWorker(factory,config,environment,NullLogger<NotificationBrokerWorker>.Instance);
        await worker.StartAsync(default);
        try
        {
            await Wait(async()=>await QueueReady(config,environment));
            var one=Request(a,ownerA);await Publish(one,environment);await Publish(one,environment);
            await Wait(async()=>await Count(a)==1);
            var two=Request(b,ownerB);await Publish(two,environment);
            await Wait(async()=>await Count(b)==1);
            // Authenticated Community identity cannot claim to be Company or smuggle another tenant in the payload.
            await Publish(one,environment,"company-membership-service",a);
            await Publish(two,environment,"community-event-service",a);
            await Wait(async()=>await DeadLetterCount(config,environment)==2);
            Assert.Equal(1L,await Count(a));Assert.Equal(1L,await Count(b));
            await worker.StopAsync(default);
            var held=Request(a,ownerA);await Publish(held,environment); // Persisted in the queue while consumer is stopped.
            await BrokerCommand("stop");await BrokerCommand("start");
            await Wait(async()=>await QueueReady(config,environment));
            using var recovered=new NotificationBrokerWorker(factory,config,environment,NullLogger<NotificationBrokerWorker>.Instance);
            await recovered.StartAsync(default);
            try
            {
                await Wait(async()=>await Count(a)==2);
                await Publish(held,environment); // Delivery after uncertain ACK still creates no extra row.
                await Task.Delay(300);
                Assert.Equal(2L,await Count(a));Assert.Equal(1L,await Count(b));
                Assert.Equal(0L,await db.SqlAsync("SELECT count(*) FROM public.notification WHERE tenant_id IS NOT NULL"));
                await using var scope=host.Services.CreateAsyncScope();
                var inbox=scope.ServiceProvider.GetRequiredService<InAppNotificationService>();
                Assert.All((await inbox.ListAsync(ownerA,false,1,100,default)).Items,x=>Assert.Equal(a,x.TenantId));
                Assert.All((await inbox.ListAsync(ownerB,false,1,100,default)).Items,x=>Assert.Equal(b,x.TenantId));
                Assert.Equal(1,(await inbox.ListAsync(ownerB,false,1,100,default)).Total);
            }
            finally { await recovered.StopAsync(default); }
        }
        finally { await worker.StopAsync(default); }
    }

    private static InAppNotificationRequest Request(Guid tenant,Guid owner)=>new(Guid.NewGuid(),"EVENT_PUBLISHED",tenant,
        "Thông báo kiểm thử broker","Nội dung kiểm thử",null,null,[owner]);
    private async Task<long> Count(Guid tenant)=>(long)(await db.SqlAsync($"SELECT count(*) FROM \"{TenantSchemaNames.For(tenant)}\".notification"))!;
    private async Task Publish(InAppNotificationRequest input,IHostEnvironment environment,string producer="community-event-service",Guid? envelopeTenant=null)
    {
        var config=Config("community");
        await using var connection=await NotificationBrokerConnection.Factory(config,environment,"n8-test-producer").CreateConnectionAsync();
        await using var channel=await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled:true,publisherConfirmationTrackingEnabled:true));
        var body=JsonSerializer.SerializeToUtf8Bytes(new {version=1,producer,eventId=input.EventId,tenantId=envelopeTenant??input.TenantId,kind="IN_APP",payload=input},new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await channel.BasicPublishAsync("bizconnect.events.v1",$"notification.{producer}.in_app.v1",true,
            new BasicProperties {Persistent=true,ContentType="application/json",UserId=config["RabbitMQ:UserName"],AppId=producer,Type="IN_APP",MessageId=input.EventId.ToString("D")},body);
    }
    private static async Task<uint> DeadLetterCount(IConfiguration config,IHostEnvironment environment)
    {
        await using var connection=await NotificationBrokerConnection.Factory(config,environment,"n8-test-dlq-probe").CreateConnectionAsync();
        await using var channel=await connection.CreateChannelAsync();
        return (await channel.QueueDeclarePassiveAsync(NotificationBrokerWorker.DeadLetterQueue)).MessageCount;
    }
    private static async Task<bool> QueueReady(IConfiguration config,IHostEnvironment environment)
    {
        try {await using var connection=await NotificationBrokerConnection.Factory(config,environment,"n8-test-probe").CreateConnectionAsync();
            await using var channel=await connection.CreateChannelAsync();await channel.QueueDeclarePassiveAsync(NotificationBrokerWorker.Queue);return true;}
        catch {return false;}
    }
    private static async Task Wait(Func<Task<bool>> ready)
    {for(var i=0;i<60;i++){if(await ready())return;await Task.Delay(500);}throw new TimeoutException("Isolated broker/storage did not become ready.");}
    private async Task BrokerCommand(string action)
    {
        Assert.Matches("^bizconnect-g4-notification-tests-[a-f0-9]{32}$",container);
        var inspected=await Docker("inspect","--format","{{index .Config.Labels \"bizconnect.purpose\"}}",container);
        Assert.Equal("codex-g4-notification-tests",inspected.Trim());
        await Docker(action,container);
    }
    private static async Task<string> Docker(params string[] args)
    {
        var start=new ProcessStartInfo("docker"){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
        foreach(var arg in args)start.ArgumentList.Add(arg);
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();await error;Assert.Equal(0,process.ExitCode);return await output;
    }
}
