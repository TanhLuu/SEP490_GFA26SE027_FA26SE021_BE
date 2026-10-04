using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Builders;
using Testcontainers.RabbitMq;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[CollectionDefinition("RabbitMQ")]
public sealed class RabbitMqCollection:ICollectionFixture<PostgreSqlFixture>,ICollectionFixture<RabbitMqFixture>{}
public sealed class RabbitMqFixture:IAsyncLifetime
{
    public const string Image="rabbitmq:4.3.4-management@sha256:cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a";
    private readonly string password=Guid.NewGuid().ToString("N");
    private RabbitMqContainer? container;
    public async Task InitializeAsync()
    {
        container=new RabbitMqBuilder(Image).WithUsername("billing-test-publisher").WithPassword(password)
            .WithImagePullPolicy(PullPolicy.Missing)
            // Bound startup without depending on Docker log streaming.
            // No root Erlang CLI during bootstrap: avoid cookie ownership races.
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(
                5672, wait => wait.WithTimeout(TimeSpan.FromSeconds(90))))
            .Build();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        try
        {
            await container.StartAsync(deadline.Token);
            // TCP alone is insufficient: require native AMQP authentication before tests.
            await using var probe = await Options().Factory().CreateConnectionAsync(deadline.Token);
        }
        catch{await container.DisposeAsync();throw;}
    }
    public RabbitMqOptions Options()=>new(){Enabled=true,HostName=container!.Hostname,Port=container.GetMappedPublicPort(5672),
        VirtualHost="/",UserName="billing-test-publisher",Password=password,TlsEnabled=false,TimeoutSeconds=3,RecoverySeconds=1};
    public async Task<IConnection> ConnectAsync()=>await Options().Factory().CreateConnectionAsync();
    public async Task StopBrokerAsync()=>Assert.Equal(0,(await container!.ExecAsync(["rabbitmqctl","stop_app"])).ExitCode);
    public async Task StartBrokerAsync()=>Assert.Equal(0,(await container!.ExecAsync(["rabbitmqctl","start_app"])).ExitCode);
    public async Task<long> UnackedAsync(string queue)
    {
        var result=await container!.ExecAsync(["rabbitmqctl","list_queues","name","messages_unacknowledged","--silent"]);
        var row=result.Stdout.Split('\n').Select(x=>x.Trim().Split('\t')).Single(x=>x[0]==queue);
        return long.Parse(row[1]);
    }
    public async Task DisposeAsync(){if(container is not null)await container.DisposeAsync();}
}
internal sealed class DeliveryEnvironment(string name="Testing"):IHostEnvironment
{
    public string EnvironmentName{get;set;}=name;
    public string ApplicationName{get;set;}="billing-test";
    public string ContentRootPath{get;set;}=AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
}