using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BizConnect.CompanyMembership.Infrastructure.Delivery;
using Xunit;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application;
using BizConnect.CompanyMembership.Infrastructure;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
namespace BizConnect.CompanyMembership.IntegrationTests;

// Real broker and production TLS factory. An ephemeral CA is trusted ONLY for this workflow,
// in the current-user OS store, and removed in finally. No certificate callback or trust-all.

public sealed class AmqpsAssertions
{
    public async Task ConsumerTlsAndLeastPrivilege(PostgreSqlFixture fixture)
    {
        var container="company-p7-tls-"+Guid.NewGuid().ToString("N");
        var directory=Path.Combine(Path.GetTempPath(),container);Directory.CreateDirectory(directory);
        using var key=RSA.Create(2048);using var serverKey=RSA.Create(2048);using var wrongKey=RSA.Create(2048);
        var now=DateTimeOffset.UtcNow;
        var rootRequest=new CertificateRequest("CN="+container,key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        rootRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(rootRequest.PublicKey,false));
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
        rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign|X509KeyUsageFlags.CrlSign,true));
        using var root=rootRequest.CreateSelfSigned(now.AddMinutes(-5),now.AddDays(1));
        await using var crl = new LocalCrl(new CertificateRevocationListBuilder().Build(root, 1, now.AddHours(12), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, now.AddMinutes(-2)));
        var serverRequest=new CertificateRequest("CN=company-test.local",serverKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        serverRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
        serverRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
        serverRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new System.Security.Cryptography.OidCollection {new("1.3.6.1.5.5.7.3.1")},true));
        serverRequest.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([crl.Url]));
        var san=new SubjectAlternativeNameBuilder();san.AddDnsName("company-test.local");serverRequest.CertificateExtensions.Add(san.Build());
        using var server=serverRequest.Create(root,now.AddMinutes(-3),now.AddHours(12),RandomNumberGenerator.GetBytes(16));
        var otherRequest=new CertificateRequest("CN=company-wrong-ca",wrongKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        otherRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
        using var other=otherRequest.CreateSelfSigned(now.AddMinutes(-5),now.AddDays(1));
        var password=Guid.NewGuid().ToString("N");const string user="company-tls-runtime",publisher="billing-tls-publisher";
        using var store=new X509Store(StoreName.Root,StoreLocation.CurrentUser);store.Open(OpenFlags.ReadWrite);
        using var trust=new X509Certificate2(root.Export(X509ContentType.Cert));
        try
        {
            File.WriteAllText(Path.Combine(directory,"ca.pem"),root.ExportCertificatePem());
            File.WriteAllText(Path.Combine(directory,"server.pem"),server.ExportCertificatePem());
            File.WriteAllText(Path.Combine(directory,"server-key.pem"),serverKey.ExportPkcs8PrivateKeyPem());
            File.WriteAllText(Path.Combine(directory,"rabbitmq.conf"),"listeners.tcp = none\nlisteners.ssl.default = 5671\nssl_options.cacertfile = /tls/ca.pem\nssl_options.certfile = /tls/server.pem\nssl_options.keyfile = /tls/server-key.pem\nssl_options.verify = verify_none\nssl_options.fail_if_no_peer_cert = false\n");
            // Server uses password authentication, not mutual TLS. Client server-chain/name/revocation checks remain strict.
            const string image="rabbitmq:4.3.4-management@sha256:cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a";
            await Docker("run","-d","--name",container,"--publish","127.0.0.1::5671","--mount","type=bind,source="+directory+",target=/tls,readonly",
                "--mount","type=bind,source="+Path.Combine(directory,"rabbitmq.conf")+",target=/etc/rabbitmq/rabbitmq.conf,readonly",
                "--env","RABBITMQ_DEFAULT_USER="+publisher,"--env","RABBITMQ_DEFAULT_PASS="+password,image);
            await Running(container);
            await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_user_tags",publisher);
            await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","add_user",user,password);
            const string resources="^(bizconnect\\.events\\.v1|bizconnect\\.dlx\\.v1|company-membership\\.billing-events(\\.dlq)?\\.v1)$";
            const string writes="^(bizconnect\\.dlx\\.v1|company-membership\\.billing-events(\\.dlq)?\\.v1)$";
            await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_permissions","-p","/",user,resources,writes,resources);
            var options=new RabbitMqOptions {Enabled=true,HostName="127.0.0.1",Port=await Port(container),VirtualHost="/",UserName=user,Password=password,
                BillingPublisherUser=publisher,TlsEnabled=true,TlsServerName="company-test.local",TimeoutSeconds=3,RecoverySeconds=1};
            Assert.True(options.Valid("Production"));
            store.Add(trust);
            await using var database=await fixture.CreateDatabaseAsync();
            await using(var db=database.OpenContext())
            {
                var nowUtc=DateTimeOffset.UtcNow;var company=Guid.NewGuid();var tenant=Guid.NewGuid();var tier=Guid.NewGuid();var application=Guid.NewGuid();var invoice=Guid.NewGuid();var member=Guid.NewGuid();
                db.AddRange(new Company {CompanyId=company,TaxId=company.ToString("N"),LegalName="TLS legal",DisplayName="TLS",Status=CompanyStatus.ACTIVE,VerifiedAt=nowUtc,CreatedAt=nowUtc,UpdatedAt=nowUtc},
                    new MembershipTier {TierId=tier,TenantId=tenant,Code="TLS",Name="TLS",Status=ActiveStatus.ACTIVE,CreatedAt=nowUtc,UpdatedAt=nowUtc},
                    new MembershipApplication {ApplicationId=application,CompanyId=company,TenantId=tenant,RequestedTierId=tier,ApprovedTierId=tier,Status=MembershipApplicationStatus.APPROVED,SubmittedByAccountId=Guid.NewGuid(),CreatedAt=nowUtc,UpdatedAt=nowUtc},
                    new Membership {MembershipId=member,CompanyId=company,TenantId=tenant,TierId=tier,SourceType=MembershipSourceType.APPLICATION,SourceId=application,Status=MembershipStatus.PENDING_FEE,BillingInvoiceId=invoice,CreatedAt=nowUtc,UpdatedAt=nowUtc});
                await db.SaveChangesAsync();
                var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {["ConnectionStrings:DefaultConnection"]=db.Database.GetConnectionString()}).Build();
                var services=new ServiceCollection();services.AddApplication();services.AddInfrastructure(config);
                await using var provider=services.BuildServiceProvider();
                var consumer=new BillingInboxConsumer(provider.GetRequiredService<IServiceScopeFactory>(),options,TimeProvider.System,NullLogger<BillingInboxConsumer>.Instance);
                await using var connection=new RabbitMqConnection(options,new ProductionEnvironment());
                await using var channel=await connection.OpenChannelAsync(default);
                await consumer.StartAsync(channel,default);Assert.True(consumer.IsConsuming);
                await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_topic_permissions","-p","/",user,options.Exchange,"^$","^billing\\.invoice\\.status_changed\\.v1$");
                await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_topic_permissions","-p","/",user,options.DeadLetterExchange,"^company-membership\\.billing-events\\.v1$","^company-membership\\.billing-events\\.v1$");
                await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_permissions","-p","/",publisher,"^$","^bizconnect\\.events\\.v1$","^$");
                await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_topic_permissions","-p","/",publisher,options.Exchange,"^billing\\.invoice\\.status_changed\\.v1$","^$");
                var publisherOptions=new RabbitMqOptions {HostName=options.HostName,Port=options.Port,VirtualHost="/",UserName=publisher,Password=password,TlsEnabled=true,TlsServerName=options.TlsServerName,TimeoutSeconds=3};
                await using var sender=await publisherOptions.Factory().CreateConnectionAsync();
                await using var sending=await sender.CreateChannelAsync(new CreateChannelOptions(true,true));
                var eventId=Guid.NewGuid();
                var body=JsonSerializer.Serialize(new {eventId,eventType=RabbitMqOptions.EventType,payloadVersion=1,occurredAt=nowUtc,producerService="billing-payment-service",aggregateType="Invoice",aggregateId=invoice,
                    payload=new {invoiceId=invoice,sourceType="MEMBERSHIP_FEE",sourceId=application,tenantId=tenant,payerType="COMPANY",payerId=company,payeeType="TENANT",payeeId=tenant,fromStatus="ISSUED",toStatus="PAID",occurredAt=nowUtc}});
                var properties=new BasicProperties {UserId=publisher,MessageId=eventId.ToString(),Type=RabbitMqOptions.EventType,ContentType="application/json",ContentEncoding="utf-8",Persistent=true};
                await sending.BasicPublishAsync(options.Exchange,RabbitMqOptions.EventType,true,properties,Encoding.UTF8.GetBytes(body));
                await Wait(async()=>await db.Memberships.AsNoTracking().AnyAsync(x=>x.MembershipId==member&&x.Status==MembershipStatus.ACTIVE));
                var activated=(await db.Memberships.AsNoTracking().SingleAsync(x=>x.MembershipId==member)).ActivatedAt;
                await sending.BasicPublishAsync(options.Exchange,RabbitMqOptions.EventType,true,properties,Encoding.UTF8.GetBytes(body));
                await sending.BasicPublishAsync(options.Exchange,RabbitMqOptions.EventType,true,properties,"{malformed}"u8.ToArray());
                await Wait(async()=> (await channel.QueueDeclarePassiveAsync(options.DeadLetterQueue)).MessageCount==1);
                await Wait(async()=> (await channel.QueueDeclarePassiveAsync(options.Queue)).MessageCount==0);
                Assert.Equal(activated,(await db.Memberships.AsNoTracking().SingleAsync(x=>x.MembershipId==member)).ActivatedAt);
                Assert.Equal(1,await db.MembershipHistories.CountAsync(x=>x.MembershipId==member));
                Assert.Equal(1,await db.OutboxMessages.CountAsync());
                await using var aclConnection=await options.Factory().CreateConnectionAsync();
                foreach(var command in new Func<IChannel,Task>[] {
                    async c=>await c.ExchangeDeclareAsync("other.exchange",ExchangeType.Topic,true,false),
                    async c=>await c.BasicGetAsync("unrelated.queue",false),
                    async c=>await c.QueueBindAsync(options.Queue,options.Exchange,"other.service.v1"),
                    async c=>await c.BasicPublishAsync(options.Exchange,RabbitMqOptions.EventType,false,new BasicProperties {UserId=user},"{}"u8.ToArray())})
                {
                    await using var denied=await aclConnection.CreateChannelAsync(new CreateChannelOptions(true,true));
                    await Assert.ThrowsAnyAsync<Exception>(()=>command(denied));
                    Assert.Equal((ushort)403,denied.CloseReason!.ReplyCode);
                }
            }
            options.TlsServerName="wrong-name.local";
            await RejectTls(options);options.TlsServerName="company-test.local";
            using var wrongServer=serverRequest.Create(other,now.AddMinutes(-3),now.AddHours(12),RandomNumberGenerator.GetBytes(16));
            File.WriteAllText(Path.Combine(directory,"server.pem"),wrongServer.ExportCertificatePem());
            await Docker("restart",container);options.Port=await Port(container);await Running(container);
            await RejectTls(options);
            options.TlsEnabled=false;Assert.False(options.Valid("Production"));
            await using(var connection=new RabbitMqConnection(options,new ProductionEnvironment()))
                await Assert.ThrowsAsync<InvalidOperationException>(()=>connection.OpenChannelAsync(default));
        }
        finally
        {
            // Delete only the exact ephemeral test trust entry. No broad store cleanup or TLS bypass.
            if(OperatingSystem.IsWindows())Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree("Software\\Microsoft\\SystemCertificates\\Root\\Certificates\\"+trust.Thumbprint,false);
            else store.Remove(trust);
            await DockerOk("rm","-f",container);
            var full=Path.GetFullPath(directory);var expected=Path.GetFullPath(Path.Combine(Path.GetTempPath(),container));
            if(full!=expected)throw new InvalidOperationException("Test cleanup path mismatch");
            Directory.Delete(full,true);
        }
    }
    private static async Task RejectTls(RabbitMqOptions options)
    {
        await using var connection=new RabbitMqConnection(options,new ProductionEnvironment());
        var failure=await Assert.ThrowsAnyAsync<Exception>(async()=>await connection.OpenChannelAsync(default));
        Assert.True(TlsFailure(failure),ExceptionTypes(failure));
    }
    private static async Task<int> Port(string container){var binding=(await Docker("port",container,"5671/tcp")).Trim();return int.Parse(binding[(binding.LastIndexOf(':')+1)..]);}
    private static async Task Running(string container){for(var i=0;i<60;i++){if(await DockerOk("exec","--user","rabbitmq",container,"rabbitmq-diagnostics","-q","check_running"))return;await Task.Delay(500);}throw new InvalidOperationException("Owned TLS broker unavailable");}
    private static async Task Wait(Func<Task<bool>> predicate){using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));while(!await predicate()){await Task.Delay(100,timeout.Token);}}
    private sealed class ProductionEnvironment:IHostEnvironment
    {
        public string EnvironmentName {get;set;}="Production";
        public string ApplicationName {get;set;}="CompanyTlsTest";
        public string ContentRootPath {get;set;}="";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider {get;set;}=new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
    // OS chain validation fetches a real signed, empty CRL from a loopback-only endpoint.
    // Revocation checks remain enabled; absence of a CRL must not be worked around by a bypass.
    private sealed class LocalCrl : IAsyncDisposable
    {
        private readonly System.Net.Sockets.TcpListener listener = new(System.Net.IPAddress.Loopback,0);
        private readonly CancellationTokenSource stopping = new(); private readonly Task loop;
        public string Url {get;}
        public LocalCrl(byte[] body)
        {
            listener.Start();Url="http://127.0.0.1:"+((System.Net.IPEndPoint)listener.LocalEndpoint).Port+"/ca.crl";
            loop=Task.Run(async()=>
            {
                try
                {
                    while(!stopping.IsCancellationRequested)
                    {
                        using var client=await listener.AcceptTcpClientAsync(stopping.Token);await using var stream=client.GetStream();
                        var request=new byte[8192];await stream.ReadAsync(request,stopping.Token);
                        var header=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/pkix-crl\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header,stopping.Token);await stream.WriteAsync(body,stopping.Token);
                    }
                }
                catch(OperationCanceledException) when(stopping.IsCancellationRequested){}
                catch(System.Net.Sockets.SocketException) when(stopping.IsCancellationRequested){}
            });
        }
        public async ValueTask DisposeAsync(){stopping.Cancel();listener.Stop();await loop;stopping.Dispose();}
    }
    private static string ExceptionTypes(Exception error) => error.GetType().Name + (error is AggregateException aggregate
        ? ":"+string.Join(",",aggregate.InnerExceptions.Select(ExceptionTypes)) : error.InnerException is null ? "" : ":"+ExceptionTypes(error.InnerException));
    private static bool TlsFailure(Exception error) => error is System.Security.Authentication.AuthenticationException ||
        error is AggregateException aggregate && aggregate.InnerExceptions.Any(TlsFailure) || error.InnerException is not null && TlsFailure(error.InnerException);
    private static async Task<string> Docker(params string[] args)
    {
        var (code,output)=await Run(args);Assert.True(code==0,"Owned TLS broker operation failed.");return output;
    }
    private static async Task<bool> DockerOk(params string[] args)=>(await Run(args)).Code==0;
    private static async Task<(int Code,string Output)> Run(string[] args)
    {
        var start=new ProcessStartInfo("docker"){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
        foreach(var arg in args)start.ArgumentList.Add(arg);
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(2));await process.WaitForExitAsync(deadline.Token);var stderr=await error;
        return(process.ExitCode,(await output)+stderr);
    }
}
