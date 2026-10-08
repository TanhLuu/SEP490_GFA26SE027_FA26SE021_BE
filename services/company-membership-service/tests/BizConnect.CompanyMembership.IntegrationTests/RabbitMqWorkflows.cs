using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Delivery;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RabbitMQ.Client;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

// Three discovered workflows, real applications/broker/PostgreSQL. No mock event handler/publisher.
[Collection("PostgreSQL")]
public sealed class RabbitMqWorkflows(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task BillingOutboxToCompanyPaidActivation_DuplicateAndCommitBarrier()
    {
        await using var stack = await BrokerStack.CreateAsync();
        var (eventId, memberId) = await stack.SeedBillingAndMembershipAsync();
        await stack.StartBillingAsync();
        await stack.WaitAsync(async () => await stack.CompanyStatusAsync(memberId) == "ACTIVE");
        await using var db = stack.CompanyContext();
        var member = await db.Memberships.SingleAsync(x => x.MembershipId == memberId);
        var activatedAt = member.ActivatedAt;
        Assert.NotNull(activatedAt);
        Assert.Equal(1, await db.MembershipHistories.CountAsync(x => x.MembershipId == memberId && x.EventType == "ACTIVATED"));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.EventType == "company.membership.activated.v1"));
        Assert.Equal(InboxStatus.PROCESSED, (await db.InboxMessages.SingleAsync(x => x.EventId == eventId)).Status);
        await stack.WaitAsync(async () => await stack.BillingStatusAsync(eventId) == "PUBLISHED");
        // Replay the same durable Outbox identity through the actual Billing publisher.
        await stack.BillingSqlAsync("UPDATE \"OutboxMessage\" SET status='PENDING',published_at=NULL,retry_count=0,last_error=NULL WHERE event_id=@id", eventId);
        await stack.WaitAsync(async () => await stack.BillingStatusAsync(eventId) == "PUBLISHED");
        await stack.WaitQueueEmptyAsync();
        await db.Entry(member).ReloadAsync();
        Assert.Equal(activatedAt, member.ActivatedAt);
        Assert.Equal(1, await db.InboxMessages.CountAsync(x => x.EventId == eventId));
        Assert.Equal(1, await db.MembershipHistories.CountAsync(x => x.EventType == "ACTIVATED"));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.EventType == "company.membership.activated.v1"));

        // The existing transaction is deliberately blocked AFTER SQL, BEFORE commit. No ACK can escape.
        await stack.StopBillingAsync();
        var (blockedEvent, blockedMember) = await stack.SeedBillingAndMembershipAsync();
        await using var lockConnection = new NpgsqlConnection(stack.CompanyConnection);
        await lockConnection.OpenAsync();
        await using var transaction = await lockConnection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand("SELECT membership_id FROM \"Membership\" WHERE membership_id=@id FOR UPDATE", lockConnection, transaction))
        { command.Parameters.AddWithValue("id", blockedMember); await command.ExecuteScalarAsync(); }
        await stack.StartBillingAsync();
        await stack.WaitAsync(async () => await stack.BillingStatusAsync(blockedEvent) == "PUBLISHED");
        await Task.Delay(1200);
        Assert.Equal("PENDING_FEE", await stack.CompanyStatusAsync(blockedMember));
        Assert.False(await db.InboxMessages.AnyAsync(x => x.EventId == blockedEvent));
        Assert.True(await stack.UnackedAsync() > 0);
        await transaction.CommitAsync();
        await stack.WaitAsync(async () => await stack.CompanyStatusAsync(blockedMember) == "ACTIVE");
        await stack.WaitQueueEmptyAsync();
    }

    [Fact]
    public async Task NonPaidPoisonProducerDlqAndDurableCorrelationRetry()
    {
        await using var stack = await BrokerStack.CreateAsync();
        var (eventId, memberId) = await stack.SeedBillingAndMembershipAsync("PARTIALLY_PAID");
        await stack.StartBillingAsync();
        await stack.WaitAsync(async () => await stack.InboxProcessedAsync(eventId));
        Assert.Equal("PENDING_FEE", await stack.CompanyStatusAsync(memberId));
        var body = await stack.EnvelopeAsync(eventId);
        await stack.PublishAsync(body, user: stack.EvilUser);
        await stack.PublishAsync(body.Replace("billing-payment-service", "untrusted-service"));
        await stack.PublishAsync(body.Replace("\"payloadVersion\":1", "\"payloadVersion\":2"));
        await stack.PublishAsync("{malformed}");
        await stack.PublishAsync(body.Replace(eventId.ToString(), "not-a-uuid"));
        await stack.PublishAsync(body.Replace(RabbitMqOptions.EventType, "unknown.v1"));
        await stack.WaitAsync(async () => await stack.DlqCountAsync() == 6);
        await using var db = stack.CompanyContext();
        Assert.Single(await db.InboxMessages.ToArrayAsync());
        Assert.Empty(await db.MembershipHistories.ToArrayAsync());
        Assert.Empty(await db.OutboxMessages.ToArrayAsync());

        await stack.StopBillingAsync();
        var (retryEvent, retryMember) = await stack.SeedBillingAndMembershipAsync();
        var member = await db.Memberships.SingleAsync(x => x.MembershipId == retryMember);
        var invoiceId = member.BillingInvoiceId;
        member.BillingInvoiceId = null; await db.SaveChangesAsync();
        await stack.StartBillingAsync();
        await stack.WaitAsync(async () => await db.InboxMessages.AsNoTracking().AnyAsync(x => x.EventId == retryEvent && x.Status == InboxStatus.FAILED));
        await stack.WaitQueueEmptyAsync(); // Committed FAILED Inbox now owns retry; broker has ACKed.
        await db.Entry(member).ReloadAsync(); member.BillingInvoiceId = invoiceId; await db.SaveChangesAsync();
        // Restart proves the retry schedule is persisted rather than a process-local timer.
        await stack.RestartCompanyAsync();
        await stack.WaitAsync(async () => await stack.CompanyStatusAsync(retryMember) == "ACTIVE");
        var recovered = await db.InboxMessages.AsNoTracking().SingleAsync(x => x.EventId == retryEvent);
        Assert.Equal(InboxStatus.PROCESSED, recovered.Status); Assert.InRange(recovered.RetryCount, 1, 8);
        Assert.Equal(1, await db.MembershipHistories.CountAsync(x => x.MembershipId == retryMember && x.EventType == "ACTIVATED"));
        // Force failure before durable intake. One delayed requeue then DLQ, no silent ACK/business mutation.
        await stack.StopBillingAsync();
        var (failedEvent, failedMember) = await stack.SeedBillingAndMembershipAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION test_reject_intake() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'CONTROLLED_INTAKE_FAILURE'; END $$;
            CREATE TRIGGER test_reject_intake BEFORE INSERT ON "InboxMessage" FOR EACH ROW EXECUTE FUNCTION test_reject_intake();
            """);
        try
        {
            await stack.StartBillingAsync();
            await stack.WaitAsync(async () => await stack.DlqCountAsync() == 7);
            Assert.Equal("PENDING_FEE", await stack.CompanyStatusAsync(failedMember));
            Assert.False(await db.InboxMessages.AnyAsync(x => x.EventId == failedEvent));
        }
        finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER test_reject_intake ON \"InboxMessage\"; DROP FUNCTION test_reject_intake();"); }
        // Explicit transport fail-closed policy, including invalid option parsing.
        var options = stack.Options();
        Assert.False(options.Valid("Production"));
        options.TlsEnabled = true; options.TlsServerName = "broker.example.invalid";
        Assert.True(options.Valid("Production"));
        Assert.Equal(System.Net.Security.SslPolicyErrors.None, options.Factory().Ssl.AcceptablePolicyErrors);
        Assert.True(options.Factory().Ssl.CheckCertificateRevocation);
        options.Prefetch = 0; Assert.False(options.Valid("Testing"));
    }

    [Fact]
    public async Task CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence()
    {
        await new AmqpsAssertions().ConsumerTlsAndLeastPrivilege(fixture);
        await using var stack = await BrokerStack.CreateAsync();
        Assert.Equal("1654", (await stack.DockerAsync("exec", await stack.ContainerAsync("company-membership-service"), "id", "-u")).Trim());
        Assert.Equal("app", (await stack.DockerAsync("exec", await stack.ContainerAsync("company-membership-service"), "id", "-un")).Trim());
        Assert.Equal(HttpStatusCode.OK, await stack.HttpStatusAsync("/health/live"));
        Assert.Equal(HttpStatusCode.OK, await stack.HttpStatusAsync("/health/ready"));
        var swagger = JsonDocument.Parse(await stack.Http.GetStringAsync(stack.CompanyUrl + "/swagger/v1/swagger.json"));
        var paths = swagger.RootElement.GetProperty("paths");
        // Discovery (2d3fb56) and private Community authority (a2192f8) add five
        // paths/operations to the original 110/145 contract. Keep exact drift guards
        // and verify those additions remain authenticated operations.
        Assert.Equal(115, paths.EnumerateObject().Count());
        Assert.Equal(150, paths.EnumerateObject().Sum(x => x.Value.EnumerateObject().Count()));
        foreach (var (route, method) in new[]
        {
            ("/api/business-registrations/mine", "get"),
            ("/api/association/tenants/{tenantId}/company-lookup", "get"),
            ("/api/internal/community/tenants/{tenantId}/targets/validate", "post"),
            ("/api/internal/community/tenants/{tenantId}/companies/{companyId}/membership-context", "get"),
            ("/api/internal/community/tenants/{tenantId}/voting-eligibility", "post")
        })
        {
            var operation = paths.GetProperty(route).GetProperty(method);
            Assert.NotEmpty(operation.GetProperty("security").EnumerateArray());
        }
        var brokerId = await stack.ContainerAsync("rabbitmq");
        Assert.Equal("4.3.4", (await stack.DockerAsync("exec", brokerId, "rabbitmq-diagnostics", "-q", "server_version")).Trim());
        Assert.Contains("rabbitmq-data", await stack.DockerAsync("inspect", "--format", "{{json .Mounts}}", brokerId));
        await stack.ComposeAsync("stop", "rabbitmq");
        await stack.WaitAsync(async () => await stack.HttpStatusAsync("/health/ready") == HttpStatusCode.ServiceUnavailable);
        Assert.Equal(HttpStatusCode.OK, await stack.HttpStatusAsync("/health/live"));
        var (eventId, memberId) = await stack.SeedBillingAndMembershipAsync();
        await stack.StartBillingAsync();
        await Task.Delay(1500);
        Assert.Equal("PENDING_FEE", await stack.CompanyStatusAsync(memberId));
        Assert.Equal("PENDING", await stack.BillingStatusAsync(eventId));
        await stack.ComposeAsync("start", "rabbitmq");
        await stack.WaitAsync(async () => await stack.HttpStatusAsync("/health/ready") == HttpStatusCode.OK);
        await stack.WaitAsync(async () => await stack.CompanyStatusAsync(memberId) == "ACTIVE");
        // Recreating the broker keeps its named volume, users, durable queues and bindings.
        await stack.ComposeAsync("up", "--detach", "--no-deps", "--force-recreate", "rabbitmq");
        await stack.WaitAsync(async () => await stack.HttpStatusAsync("/health/ready") == HttpStatusCode.OK);
        await stack.StopBillingAsync();
        var (_, secondMember) = await stack.SeedBillingAndMembershipAsync();
        await stack.StartBillingAsync();
        await stack.WaitAsync(async () => await stack.CompanyStatusAsync(secondMember) == "ACTIVE");
        await stack.ProductionSwaggerAsync();
        await using var db = stack.CompanyContext();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(3, (await db.Database.GetAppliedMigrationsAsync()).Count());
    }
}

// Owned Compose project only. Generated overrides/ephemeral credentials stay in ignored artifacts.
// Billing binaries/image are read-only runtime prerequisites; no Billing DbContext or ProjectReference here.
internal sealed class BrokerStack : IAsyncDisposable
{
    private readonly string root;
    private readonly string project = "company-p7-" + Guid.NewGuid().ToString("N")[..12];
    private readonly string password = Guid.NewGuid().ToString("N");
    private readonly Dictionary<string, string> environment = new();
    private string artifact = "";
    private string billingContainer = "";
    private string companyConnection = "";
    private string billingConnection = "";
    public string BillingUser => "billing_" + project.Replace('-', '_');
    public string CompanyUser => "company_" + project.Replace('-', '_');
    public string EvilUser => "other_" + project.Replace('-', '_');
    public string CompanyConnection => companyConnection;
    public string CompanyUrl { get; private set; } = "";
    public HttpClient Http { get; } = new() { Timeout = TimeSpan.FromSeconds(10) };
    private BrokerStack()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) directory = directory.Parent;
        root = directory?.FullName ?? throw new InvalidOperationException("Company repository root unavailable.");
    }
    public static async Task<BrokerStack> CreateAsync()
    {
        var stack = new BrokerStack();
        try { await stack.InitializeAsync(); return stack; }
        catch { await stack.DisposeAsync(); throw; }
    }
    private async Task InitializeAsync()
    {
        artifact = Path.Combine(root, ".artifacts", "company-membership", "phase7", project);
        Directory.CreateDirectory(artifact);
        environment["POSTGRES_PASSWORD"] = password;
        environment["COMPANY_MEMBERSHIP_DB_PASSWORD"] = password;
        environment["BILLING_PAYMENT_DB_PASSWORD"] = password;
        environment["RABBITMQ_DEFAULT_USER"] = BillingUser;
        environment["RABBITMQ_DEFAULT_PASS"] = password;
        environment["RABBITMQ_VHOST"] = "bizconnect";
        environment["RABBITMQ_COMPANY_USER"] = CompanyUser;
        environment["RABBITMQ_COMPANY_PASSWORD"] = password;
        environment["RABBITMQ_BILLING_USER"] = BillingUser;
        environment["COMPANY_RABBITMQ_ENABLED"] = "true";
        File.WriteAllText(Path.Combine(artifact, "override.yml"), """
            services:
              postgres:
                image: pgvector/pgvector:pg18
                ports: !override ["127.0.0.1::5432"]
              rabbitmq:
                ports: !override ["127.0.0.1::5672", "127.0.0.1::15672"]
              company-membership-service:
                image: bizconnect-company-phase7:20261004
                build: !reset null
                ports: !override ["127.0.0.1::8080"]
                environment:
                  RabbitMQ__RecoverySeconds: "1"
                  RabbitMQ__TimeoutSeconds: "2"
            """);
        await ComposeAsync("up", "--detach", "--wait", "--wait-timeout", "90", "postgres", "rabbitmq");
        var postgresPort = await PortAsync("postgres", "5432/tcp");
        companyConnection = new NpgsqlConnectionStringBuilder { Host = "127.0.0.1", Port = postgresPort, Database = "company_membership_db",
            Username = "company_membership_user", Password = password, Timeout = 3 }.ConnectionString;
        billingConnection = new NpgsqlConnectionStringBuilder(companyConnection) { Database = "billing_payment_db", Username = "billing_payment_user" }.ConnectionString;
        await using (var db = CompanyContext()) await db.Database.MigrateAsync();
        await ProbeAsync("migrate");
        var broker = await ContainerAsync("rabbitmq");
        // Broker verifies UserId; test publishers have no administrator/impersonator tags.
        await DockerAsync("exec", broker, "rabbitmqctl", "set_user_tags", BillingUser);
        foreach (var user in new[] { CompanyUser, EvilUser })
        {
            await DockerAsync("exec", broker, "rabbitmqctl", "add_user", user, password);
            await DockerAsync("exec", broker, "rabbitmqctl", "set_permissions", "-p", "bizconnect", user, ".*", ".*", ".*");
        }
        await ComposeAsync("up", "--detach", "--no-build", "company-membership-service");
        CompanyUrl = "http://127.0.0.1:" + await PortAsync("company-membership-service", "8080/tcp");
        await WaitAsync(async () => await HttpStatusAsync("/health/ready") == HttpStatusCode.OK);
        await using var conn = new NpgsqlConnection(companyConnection); await conn.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT current_user, current_database(), (SELECT rolsuper FROM pg_roles WHERE rolname=current_user)", conn);
        await using var reader = await command.ExecuteReaderAsync(); await reader.ReadAsync();
        Assert.Equal("company_membership_user", reader.GetString(0)); Assert.Equal("company_membership_db", reader.GetString(1)); Assert.False(reader.GetBoolean(2));
        await reader.DisposeAsync();
        await using var schema = new NpgsqlCommand("""
            SELECT json_build_object('currentUser',current_user,'database',current_database(),'superuser',
              (SELECT rolsuper FROM pg_roles WHERE rolname=current_user),'postgres',current_setting('server_version'),
              'tables',(SELECT count(*) FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory'),
              'columns',(SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'),
              'migrations',(SELECT json_agg("MigrationId" ORDER BY "MigrationId") FROM "__EFMigrationsHistory"),
              'restrictForeignKeys',(SELECT count(*) FROM pg_constraint WHERE contype='f' AND confdeltype='r' AND connamespace='public'::regnamespace),
              'checks',(SELECT count(*) FROM pg_constraint WHERE contype='c' AND connamespace='public'::regnamespace),
              'externalForeignKeys',(SELECT count(*) FROM pg_constraint c JOIN pg_attribute a ON a.attrelid=c.conrelid AND a.attnum=ANY(c.conkey)
                WHERE c.contype='f' AND c.connamespace='public'::regnamespace AND (a.attname='tenant_id' OR a.attname LIKE '%account_id' OR a.attname='billing_invoice_id')));
            """, conn);
        var evidence = (string)(await schema.ExecuteScalarAsync())!;
        using var parsed = JsonDocument.Parse(evidence);
        Assert.Equal(32, parsed.RootElement.GetProperty("tables").GetInt32());
        Assert.Equal(281, parsed.RootElement.GetProperty("columns").GetInt32());
        Assert.Equal(39, parsed.RootElement.GetProperty("restrictForeignKeys").GetInt32());
        Assert.Equal(35, parsed.RootElement.GetProperty("checks").GetInt32());
        Assert.Equal(0, parsed.RootElement.GetProperty("externalForeignKeys").GetInt32());
        File.WriteAllText(Path.Combine(artifact, "database-result.json"), evidence);
    }
    public CompanyMembershipDbContext CompanyContext() => new(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(companyConnection).Options);
    public async Task<(Guid EventId, Guid MemberId)> SeedBillingAndMembershipAsync(string status = "PAID")
    {
        var eventId = Guid.Parse((await ProbeAsync("seed")).Trim());
        await using var conn = new NpgsqlConnection(billingConnection); await conn.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT payload::text FROM \"OutboxMessage\" WHERE event_id=@id", conn);
        command.Parameters.AddWithValue("id", eventId);
        var payload = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>((string)(await command.ExecuteScalarAsync())!)!;
        var invoice = payload["invoiceId"].GetGuid(); var tenant = payload["tenantId"].GetGuid();
        var company = payload["payerId"].GetGuid(); var application = payload["sourceId"].GetGuid(); var tier = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        var member = new Membership { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = tenant, TierId = tier,
            SourceType = MembershipSourceType.APPLICATION, SourceId = application, Status = MembershipStatus.PENDING_FEE,
            BillingInvoiceId = invoice, CreatedAt = now, UpdatedAt = now };
        await using var db = CompanyContext();
        db.AddRange(new Company { CompanyId = company, TaxId = company.ToString("N"), LegalName = "E2E Legal", DisplayName = "E2E",
                Status = CompanyStatus.ACTIVE, VerifiedAt = now, CreatedAt = now, UpdatedAt = now },
            new MembershipTier { TierId = tier, TenantId = tenant, Code = "E2E", Name = "E2E", Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now },
            new MembershipApplication { ApplicationId = application, CompanyId = company, TenantId = tenant, RequestedTierId = tier, ApprovedTierId = tier,
                Status = MembershipApplicationStatus.APPROVED, SubmittedByAccountId = Guid.NewGuid(), ReviewedByAccountId = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now }, member);
        await db.SaveChangesAsync();
        if (status != "PAID")
        {
            await using var update = new NpgsqlCommand("UPDATE \"OutboxMessage\" SET payload=jsonb_set(payload,'{toStatus}',to_jsonb(@status::text)) WHERE event_id=@id", conn);
            update.Parameters.AddWithValue("status", status); update.Parameters.AddWithValue("id", eventId); await update.ExecuteNonQueryAsync();
            await using var invoiceUpdate = new NpgsqlCommand("UPDATE \"Invoice\" SET status=@status,paid_amount=total_amount/2 WHERE invoice_id=@id", conn);
            invoiceUpdate.Parameters.AddWithValue("status", status); invoiceUpdate.Parameters.AddWithValue("id", invoice); await invoiceUpdate.ExecuteNonQueryAsync();
            await using var historyUpdate = new NpgsqlCommand("UPDATE \"InvoiceStatusHistory\" SET to_status=@status WHERE invoice_id=@id", conn);
            historyUpdate.Parameters.AddWithValue("status", status); historyUpdate.Parameters.AddWithValue("id", invoice); await historyUpdate.ExecuteNonQueryAsync();
        }
        return (eventId, member.MembershipId);
    }
    public async Task StartBillingAsync()
    {
        billingContainer = project + "-billing";
        var values = new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["ConnectionStrings__DefaultConnection"] = new NpgsqlConnectionStringBuilder(billingConnection) { Host = "postgres", Port = 5432 }.ConnectionString,
            ["RabbitMQ__Enabled"] = "true", ["RabbitMQ__HostName"] = "rabbitmq", ["RabbitMQ__Port"] = "5672",
            ["RabbitMQ__VirtualHost"] = "bizconnect", ["RabbitMQ__UserName"] = BillingUser, ["RabbitMQ__Password"] = password,
            ["RabbitMQ__TlsEnabled"] = "false", ["RabbitMQ__RecoverySeconds"] = "1", ["RabbitMQ__TimeoutSeconds"] = "2",
            ["Workers__Outbox__Enabled"] = "true", ["Workers__Outbox__PollSeconds"] = "1" };
        var file = Path.Combine(artifact, "billing-runtime.env");
        File.WriteAllLines(file, values.Select(x => x.Key + "=" + x.Value));
        try { await DockerAsync("run", "--detach", "--name", billingContainer, "--network", project + "_default", "--env-file", file, "bizconnect-billing-phase7:20261004"); }
        finally { File.Delete(file); }
    }
    public async Task StopBillingAsync()
    { if (billingContainer.Length > 0) { await DockerAsync("rm", "--force", billingContainer); billingContainer = ""; } }
    public async Task RestartCompanyAsync()
    { await ComposeAsync("restart", "company-membership-service"); CompanyUrl = "http://127.0.0.1:" + await PortAsync("company-membership-service", "8080/tcp"); await WaitAsync(async () => await HttpStatusAsync("/health/ready") == HttpStatusCode.OK); }
    public async Task<string> CompanyStatusAsync(Guid memberId)
    { await using var db = CompanyContext(); return (await db.Memberships.AsNoTracking().SingleAsync(x => x.MembershipId == memberId)).Status.ToString(); }
    public async Task<bool> InboxProcessedAsync(Guid eventId)
    { await using var db = CompanyContext(); return await db.InboxMessages.AnyAsync(x => x.EventId == eventId && x.Status == InboxStatus.PROCESSED); }
    public async Task<string> BillingStatusAsync(Guid eventId)
    { await using var conn = new NpgsqlConnection(billingConnection); await conn.OpenAsync(); await using var cmd = new NpgsqlCommand("SELECT status FROM \"OutboxMessage\" WHERE event_id=@id", conn); cmd.Parameters.AddWithValue("id", eventId); return (string)(await cmd.ExecuteScalarAsync())!; }
    public async Task BillingSqlAsync(string sql, Guid id)
    { await using var conn = new NpgsqlConnection(billingConnection); await conn.OpenAsync(); await using var cmd = new NpgsqlCommand(sql, conn); cmd.Parameters.AddWithValue("id", id); await cmd.ExecuteNonQueryAsync(); }
    public async Task<string> EnvelopeAsync(Guid id)
    {
        await using var conn = new NpgsqlConnection(billingConnection); await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT event_type,payload_version,occurred_at,aggregate_type,aggregate_id,payload::text FROM \"OutboxMessage\" WHERE event_id=@id", conn);
        cmd.Parameters.AddWithValue("id", id); await using var reader = await cmd.ExecuteReaderAsync(); await reader.ReadAsync();
        return JsonSerializer.Serialize(new { eventId = id, eventType = reader.GetString(0), payloadVersion = reader.GetInt32(1), occurredAt = reader.GetFieldValue<DateTimeOffset>(2),
            producerService = "billing-payment-service", aggregateType = reader.GetString(3), aggregateId = reader.GetGuid(4), payload = JsonDocument.Parse(reader.GetString(5)).RootElement }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
    public RabbitMqOptions Options() => new() { Enabled = true, HostName = "127.0.0.1", Port = 5672, VirtualHost = "bizconnect", UserName = CompanyUser,
        Password = password, TlsEnabled = false, BillingPublisherUser = BillingUser, RecoverySeconds = 1, TimeoutSeconds = 2 };
    private async Task<IConnection> BrokerAsync(string? user = null)
    { var options = Options(); options.Port = await PortAsync("rabbitmq", "5672/tcp"); options.UserName = user ?? BillingUser; return await options.Factory().CreateConnectionAsync(); }
    public async Task PublishAsync(string body, string? user = null)
    {
        await using var broker = await BrokerAsync(user); await using var channel = await broker.CreateChannelAsync(new CreateChannelOptions(true, true));
        var id = Guid.NewGuid().ToString();
        try { id = JsonDocument.Parse(body).RootElement.GetProperty("eventId").GetString()!; } catch (JsonException) { }
        await channel.BasicPublishAsync("bizconnect.events.v1", RabbitMqOptions.EventType, true,
            new BasicProperties { ContentType = "application/json", ContentEncoding = "utf-8", MessageId = id, Type = RabbitMqOptions.EventType,
                UserId = user ?? BillingUser, Persistent = true }, Encoding.UTF8.GetBytes(body));
    }
    public async Task<uint> DlqCountAsync()
    { await using var broker = await BrokerAsync(); await using var channel = await broker.CreateChannelAsync(); return (await channel.QueueDeclarePassiveAsync("company-membership.billing-events.dlq.v1")).MessageCount; }
    public async Task<long> UnackedAsync()
    {
        var text = await DockerAsync("exec", await ContainerAsync("rabbitmq"), "rabbitmqctl", "list_queues", "-p", "bizconnect", "--formatter", "json", "name", "messages_unacknowledged");
        using var json = JsonDocument.Parse(text);
        return json.RootElement.EnumerateArray().Single(x => x.GetProperty("name").GetString() == "company-membership.billing-events.v1").GetProperty("messages_unacknowledged").GetInt64();
    }
    public async Task WaitQueueEmptyAsync() => await WaitAsync(async () =>
    { await using var broker = await BrokerAsync(); await using var channel = await broker.CreateChannelAsync(); return (await channel.QueueDeclarePassiveAsync("company-membership.billing-events.v1")).MessageCount == 0 && await UnackedAsync() == 0; });
    public async Task<HttpStatusCode> HttpStatusAsync(string path)
    { try { using var result = await Http.GetAsync(CompanyUrl + path); return result.StatusCode; } catch (HttpRequestException) { return 0; } }
    public async Task WaitAsync(Func<Task<bool>> predicate)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        while (!timeout.IsCancellationRequested)
        { try { if (await predicate()) return; } catch (Exception e) when (e is HttpRequestException or NpgsqlException or RabbitMQ.Client.Exceptions.BrokerUnreachableException) { } await Task.Delay(250, timeout.Token); }
        throw new InvalidOperationException("Owned runtime condition did not become ready.");
    }
    public async Task ProductionSwaggerAsync()
    {
        var name = project + "-production";
        try
        {
            await DockerAsync("run", "--detach", "--name", name, "--publish", "127.0.0.1::8080", "--env", "ASPNETCORE_ENVIRONMENT=Production",
                "--env", "ConnectionStrings__DefaultConnection=Host=127.0.0.1;Port=1;Database=unused;Username=unused;Timeout=1", "bizconnect-company-phase7:20261004");
            var portText = (await DockerAsync("port", name, "8080/tcp")).Trim(); var url = "http://127.0.0.1:" + portText[(portText.LastIndexOf(':') + 1)..];
            await WaitAsync(async () => { using var health = await Http.GetAsync(url + "/health/live"); return health.StatusCode == HttpStatusCode.OK; });
            using var swagger = await Http.GetAsync(url + "/swagger/v1/swagger.json"); Assert.Equal(HttpStatusCode.NotFound, swagger.StatusCode);
            using var ready = await Http.GetAsync(url + "/health/ready"); Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        }
        finally { await DockerAsync("rm", "--force", name); }
    }
    private async Task<string> ProbeAsync(string mode)
    {
        var path = Environment.GetEnvironmentVariable("COMPANY_PHASE6_BILLING_PROBE") ??
            Path.Combine(root + "_BillingPayment", ".artifacts", "billing-payment", "phase6-rabbitmq", "compose-probe", "bin", "Debug", "net8.0", "ComposeProbe.dll");
        if (!File.Exists(path)) throw new InvalidOperationException("Read-only built Billing Phase6 probe required; set COMPANY_PHASE6_BILLING_PROBE.");
        return await RunAsync("dotnet", new[] { path, mode }, new() { ["PROBE_DB"] = billingConnection });
    }
    public Task<string> ComposeAsync(params string[] args) => RunAsync("docker", new[] { "compose", "--project-name", project,
        "--file", Path.Combine(root, "deploy", "docker-compose.yml"), "--file", Path.Combine(artifact, "override.yml") }.Concat(args).ToArray(), environment);
    public Task<string> DockerAsync(params string[] args) => RunAsync("docker", args);
    public async Task<string> ContainerAsync(string service) => (await ComposeAsync("ps", "--quiet", service)).Trim();
    private async Task<int> PortAsync(string service, string port)
    { var binding = (await DockerAsync("port", await ContainerAsync(service), port)).Trim(); return int.Parse(binding[(binding.LastIndexOf(':') + 1)..]); }
    private async Task<string> RunAsync(string executable, string[] args, Dictionary<string, string>? env = null)
    {
        var start = new ProcessStartInfo(executable) { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        if (env is not null) foreach (var pair in env) start.Environment[pair.Key] = pair.Value;
        using var process = Process.Start(start)!; var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        try { await process.WaitForExitAsync(deadline.Token); }
        catch { process.Kill(true); throw; }
        var output = await stdout; _ = await stderr;
        // Never print process arguments or raw stderr: they may contain operational credentials.
        if (process.ExitCode != 0) throw new InvalidOperationException($"Owned {executable} operation failed; exit={process.ExitCode}.");
        return output;
    }
    public async ValueTask DisposeAsync()
    {
        Http.Dispose();
        await StopBillingAsync();
        if (artifact.Length > 0) await ComposeAsync("down", "--volumes", "--remove-orphans");
    }
}
