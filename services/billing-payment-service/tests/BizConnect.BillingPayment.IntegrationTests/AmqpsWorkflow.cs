using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;

// Real broker and production TLS factory. An ephemeral CA is trusted ONLY for this workflow,
// in the current-user OS store, and removed in finally. No certificate callback or trust-all.
[Collection("RabbitMQ"), Trait("Category", "RealBroker")]
public sealed class AmqpsWorkflow
{
    [Fact] public async Task R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E()
    {
        var container="billing-p7-tls-"+Guid.NewGuid().ToString("N");
        var directory=Path.Combine(Path.GetTempPath(),container);Directory.CreateDirectory(directory);
        using var key=RSA.Create(2048);using var serverKey=RSA.Create(2048);using var wrongKey=RSA.Create(2048);
        var now=DateTimeOffset.UtcNow;
        var rootRequest=new CertificateRequest("CN="+container,key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        rootRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(rootRequest.PublicKey,false));
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
        rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign|X509KeyUsageFlags.CrlSign,true));
        using var root=rootRequest.CreateSelfSigned(now.AddMinutes(-5),now.AddDays(1));
        await using var crl = new LocalCrl(new CertificateRevocationListBuilder().Build(root, 1, now.AddHours(12), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, now.AddMinutes(-2)));
        var serverRequest=new CertificateRequest("CN=billing-test.local",serverKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        serverRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
        serverRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
        serverRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new System.Security.Cryptography.OidCollection {new("1.3.6.1.5.5.7.3.1")},true));
        serverRequest.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([crl.Url]));
        var san=new SubjectAlternativeNameBuilder();san.AddDnsName("billing-test.local");serverRequest.CertificateExtensions.Add(san.Build());
        using var server=serverRequest.Create(root,now.AddMinutes(-3),now.AddHours(12),RandomNumberGenerator.GetBytes(16));
        var otherRequest=new CertificateRequest("CN=billing-wrong-ca",wrongKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        otherRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
        using var other=otherRequest.CreateSelfSigned(now.AddMinutes(-5),now.AddDays(1));
        var password=Guid.NewGuid().ToString("N"); const string user="billing-tls-runtime";
        using var store=new X509Store(StoreName.Root,StoreLocation.CurrentUser);store.Open(OpenFlags.ReadWrite);
        using var trust=new X509Certificate2(root.Export(X509ContentType.Cert));
        try
        {
            File.WriteAllText(Path.Combine(directory,"ca.pem"),root.ExportCertificatePem());
            File.WriteAllText(Path.Combine(directory,"server.pem"),server.ExportCertificatePem());
            File.WriteAllText(Path.Combine(directory,"server-key.pem"),serverKey.ExportPkcs8PrivateKeyPem());
            File.WriteAllText(Path.Combine(directory,"rabbitmq.conf"),"listeners.tcp = none\nlisteners.ssl.default = 5671\nssl_options.cacertfile = /tls/ca.pem\nssl_options.certfile = /tls/server.pem\nssl_options.keyfile = /tls/server-key.pem\nssl_options.verify = verify_none\nssl_options.fail_if_no_peer_cert = false\n");
            // Broker authenticates users with AMQP credentials; verify_none concerns client certs,
            // NOT Billing's server chain/hostname verification, which remains strict.
            await Docker("run","-d","--name",container,"--publish","127.0.0.1::5671","--mount","type=bind,source="+directory+",target=/tls,readonly",
                "--mount","type=bind,source="+Path.Combine(directory,"rabbitmq.conf")+",target=/etc/rabbitmq/rabbitmq.conf,readonly",
                "--env","RABBITMQ_DEFAULT_USER="+user,"--env","RABBITMQ_DEFAULT_PASS="+password,RabbitMqFixture.Image);
            for(var i=0;i<60;i++){if(await DockerOk("exec","--user","rabbitmq",container,"rabbitmq-diagnostics","-q","check_running"))break;await Task.Delay(500);}
            await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_user_tags",user);
            const string resources="^(bizconnect\\.events\\.v1|bizconnect\\.dlx\\.v1)$";
            await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_permissions","-p","/",user,resources,"^bizconnect\\.events\\.v1$","^$");
            var binding=(await Docker("port",container,"5671/tcp")).Trim();
            var options=new RabbitMqOptions {Enabled=true,HostName="127.0.0.1",Port=int.Parse(binding[(binding.LastIndexOf(':')+1)..]),
                VirtualHost="/",UserName=user,Password=password,TlsEnabled=true,TlsServerName="billing-test.local",TimeoutSeconds=3,RecoverySeconds=1};
            Assert.True(options.Valid("Production"));store.Add(trust);
            await using(var connection=new RabbitMqConnection(options,new DeliveryEnvironment("Production")))
            await using(var transport=new RabbitMqEventTransport(connection,options)) Assert.True(await transport.ReadyAsync(default));
            await Docker("exec","--user","rabbitmq",container,"rabbitmqctl","set_topic_permissions","-p","/",user,RabbitMqOptions.EventExchange,"^billing\\.(invoice\\.status_changed|refund\\.status_changed|payment_reminder\\.due)\\.v1$","^$");
            await using(var native=await options.Factory().CreateConnectionAsync())
            {
                await using(var channel=await native.CreateChannelAsync()) await Assert.ThrowsAnyAsync<Exception>(async()=>await channel.ExchangeDeclareAsync("forbidden.exchange","topic",true,false));
                await using(var denied=await native.CreateChannelAsync(new RabbitMQ.Client.CreateChannelOptions(true,true)))
                {
                    await Assert.ThrowsAnyAsync<Exception>(async()=>await denied.BasicPublishAsync(RabbitMqOptions.EventExchange,"other.service.status.v1",false,
                        new RabbitMQ.Client.BasicProperties {UserId=user}, "{}"u8.ToArray()));
                    Assert.Equal((ushort)403,denied.CloseReason!.ReplyCode);
                }
                Assert.True(native.IsOpen); // ACL denial closes channel, not authenticated connection.
            }
            options.TlsServerName="wrong-name.local";
            var failure = await Assert.ThrowsAnyAsync<Exception>(async()=>await options.Factory().CreateConnectionAsync());
            Assert.True(TlsFailure(failure), ExceptionTypes(failure));
            await using(var connection=new RabbitMqConnection(options,new DeliveryEnvironment("Production")))
            await using(var transport=new RabbitMqEventTransport(connection,options)) Assert.False(await transport.ReadyAsync(default));
            options.TlsServerName="billing-test.local";
            // Replace ONLY the test broker leaf with one signed by the wrong CA. Hostname and
            // private key remain unchanged; the wrong CA is never installed in the OS store.
            using var wrongServer=serverRequest.Create(other,now.AddMinutes(-3),now.AddHours(12),RandomNumberGenerator.GetBytes(16));
            File.WriteAllText(Path.Combine(directory,"server.pem"),wrongServer.ExportCertificatePem());
            await Docker("restart",container);
            var restartedBinding=(await Docker("port",container,"5671/tcp")).Trim();
            options.Port=int.Parse(restartedBinding[(restartedBinding.LastIndexOf(':')+1)..]);
            for(var i=0;i<60;i++){if(await DockerOk("exec","--user","rabbitmq",container,"rabbitmq-diagnostics","-q","check_running"))break;await Task.Delay(500);}
            await using(var connection=new RabbitMqConnection(options,new DeliveryEnvironment("Production")))
            await using(var transport=new RabbitMqEventTransport(connection,options)) Assert.False(await transport.ReadyAsync(default));
            var wrongCaFailure = await Assert.ThrowsAnyAsync<Exception>(async()=>await options.Factory().CreateConnectionAsync());
            Assert.True(TlsFailure(wrongCaFailure), ExceptionTypes(wrongCaFailure));
            options.TlsEnabled=false;Assert.False(options.Valid("Production"));
            await using(var connection=new RabbitMqConnection(options,new DeliveryEnvironment("Production")))
            await using(var transport=new RabbitMqEventTransport(connection,options)) Assert.False(await transport.ReadyAsync(default));
        }
        finally
        {
            try { store.Remove(trust); }
            catch (CryptographicException) when (OperatingSystem.IsWindows())
            {
                // Windows may require interactive confirmation for store removal. Delete only
                // the ephemeral certificate leaf generated here; never touch any other root.
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree("Software\\Microsoft\\SystemCertificates\\Root\\Certificates\\" + trust.Thumbprint, false);
            }
            var diagnostic=await Run(["logs",container]);
            File.WriteAllText(Path.Combine(Path.GetTempPath(),"billing-p7-amqps-startup.log"),diagnostic.Output.Replace(password,"[REDACTED]"));
            await DockerOk("rm","--force","--volumes",container);
            // Exact test-created directory only; no arbitrary path supplied by a caller.
            Directory.Delete(directory,true);
        }
        await new CompanyRuntimeAssertions().RunCurrentBillingToReadOnlyCompany();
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