using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Integration;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authorization;

public sealed class PlatformTenantAccessTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private const string Password = "PlatformIntegrationPass42!";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static AccountApiFactory Host(PostgresFixture fixture, RSA key) => new(fixture, authorizationSeed: true, settings:
        new Dictionary<string, string> { ["PlatformServiceAuthentication:Issuer"] = "https://platform.machine.test",
            ["PlatformServiceAuthentication:KeyId"] = "platform-machine-tests", ["PlatformServiceAuthentication:PublicKeyPem"] = key.ExportSubjectPublicKeyInfoPem() });
    private static async Task<Guid> Account(AccountApiFactory api)
    {
        using var client = api.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        using var result = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password, displayName = "Platform Applicant" });
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var body = await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/verify-email",
            new { token = api.Sender.LastToken(email, AccountActionTokenPurpose.EMAIL_VERIFICATION) })).StatusCode);
        return body.GetProperty("accountId").GetGuid();
    }
    private static string Token(RSA key, Guid tenant, string audience = "iam-service", string scope = "iam.tenant-access.manage", string service = "platform-tenant-service")
    {
        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("https://platform.machine.test", audience,
            [new("sub", service), new("service", service), new("scope", scope), new("tenant_id", tenant.ToString()),
                new("jti", Guid.NewGuid().ToString()), new("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)],
            now, now.AddMinutes(2), new(new RsaSecurityKey(key) { KeyId = "platform-machine-tests" }, SecurityAlgorithms.RsaSha256)));
    }
    private static Task<HttpResponseMessage> Command(HttpClient client, Guid account, Guid tenant, long version, string action, Guid? id = null) =>
        client.PostAsJsonAsync("/api/internal/platform-tenant/access", new PlatformTenantAccessCommand(id ?? Guid.NewGuid(), account, tenant, version, action));

    [Fact]
    public async Task Prepared_access_is_non_operational_exclusive_and_durable_on_replay()
    {
        using var key = RSA.Create(2048);
        await using var api = Host(fixture, key);
        var account = await Account(api); var tenant = Guid.NewGuid(); var id = Guid.NewGuid();
        using var client = api.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, tenant));
        Assert.Equal(HttpStatusCode.OK, (await Command(client, account, tenant, 1, "PREPARE", id)).StatusCode);
        var duplicate = await Command(client, account, tenant, 1, "PREPARE", id);
        Assert.True((await duplicate.Content.ReadFromJsonAsync<PlatformTenantAccessResult>(Json))!.AlreadyApplied);
        await using var db = fixture.CreateContext();
        Assert.False(await db.AccountRoleAssignments.AnyAsync(x => x.AccountId == account));
        Assert.Single(await db.InboxMessages.Where(x => x.EventId == id && x.Status == InboxMessageStatus.PROCESSED).ToArrayAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await Command(client, account, tenant, 1, "ACTIVATE", id)).StatusCode);
        var other = Guid.NewGuid(); client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, other));
        Assert.Equal(HttpStatusCode.Conflict, (await Command(client, account, other, 1, "PREPARE")).StatusCode);
    }
    [Fact]
    public async Task Activation_revocation_and_stale_commands_preserve_one_role_and_history()
    {
        using var key = RSA.Create(2048);
        await using var api = Host(fixture, key);
        var account = await Account(api); var tenant = Guid.NewGuid();
        using var client = api.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, tenant));
        Assert.Equal(HttpStatusCode.Conflict, (await Command(client, account, tenant, 3, "ACTIVATE")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Command(client, account, tenant, 1, "PREPARE")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Command(client, account, tenant, 3, "ACTIVATE")).StatusCode);
        await using var db = fixture.CreateContext();
        var stamp = await db.AccountSecurityStates.Where(x => x.AccountId == account).Select(x => x.SecurityStamp).SingleAsync();
        Assert.Single(await db.AccountRoleAssignments.Where(x => x.AccountId == account && x.Status == RoleAssignmentStatus.ACTIVE).ToArrayAsync());
        Assert.Equal(HttpStatusCode.OK, (await Command(client, account, tenant, 4, "REVOKE")).StatusCode);
        var stale = await Command(client, account, tenant, 3, "ACTIVATE");
        Assert.Equal("REVOKED", (await stale.Content.ReadFromJsonAsync<PlatformTenantAccessResult>(Json))!.State);
        Assert.False(await db.AccountRoleAssignments.AnyAsync(x => x.AccountId == account && x.Status == RoleAssignmentStatus.ACTIVE));
        Assert.NotEqual(stamp, await db.AccountSecurityStates.Where(x => x.AccountId == account).Select(x => x.SecurityStamp).SingleAsync());
        Assert.Equal(HttpStatusCode.OK, (await Command(client, account, tenant, 5, "ACTIVATE")).StatusCode);
        var assignments = await db.AccountRoleAssignments.AsNoTracking().Where(x => x.AccountId == account).ToArrayAsync();
        Assert.Equal(2, assignments.Length);
        Assert.Single(assignments, x => x.Status == RoleAssignmentStatus.ACTIVE);
    }
    [Fact]
    public async Task Machine_boundary_rejects_wrong_key_audience_caller_permission_and_tenant()
    {
        using var key = RSA.Create(2048); using var foreign = RSA.Create(2048);
        await using var api = Host(fixture, key);
        var account = await Account(api); var tenant = Guid.NewGuid();
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Command(client, account, tenant, 1, "PREPARE")).StatusCode);
        foreach (var token in new[] { Token(foreign, tenant), Token(key, tenant, "billing-payment-service"),
            Token(key, tenant, scope: "billing.platform-subscription.create"), Token(key, tenant, service: "company-membership-service") })
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Command(client, account, tenant, 1, "PREPARE")).StatusCode);
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Forbidden, (await Command(client, account, tenant, 1, "PREPARE")).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.InboxMessages.AnyAsync(x => x.AggregateId == tenant));
    }
    [Fact]
    public async Task Grpc_prepare_activate_revoke_uses_same_authenticated_lifecycle_processor()
    {
        using var key=RSA.Create(2048);await using var api=Host(fixture,key);
        var account=await Account(api);var tenant=Guid.NewGuid();using var http=api.CreateClient();
        using var channel=Grpc.Net.Client.GrpcChannel.ForAddress(http.BaseAddress!,new Grpc.Net.Client.GrpcChannelOptions {HttpClient=http,DisposeHttpClient=false});
        var invoker=channel.CreateCallInvoker();
        var headers=new Grpc.Core.Metadata { {"authorization","Bearer "+Token(key,tenant)} };
        var request=new BizConnect.Contracts.Iam.V1.AssociationAdminAccessRequest {CommandId=Guid.NewGuid().ToString("D"),AccountId=account.ToString("D"),TenantId=tenant.ToString("D"),LifecycleVersion=1};
        async Task<BizConnect.Contracts.Iam.V1.AssociationAdminAccessResponse> Execute(string action,Grpc.Core.Metadata metadata)
        {
            var method=new Grpc.Core.Method<BizConnect.Contracts.Iam.V1.AssociationAdminAccessRequest,BizConnect.Contracts.Iam.V1.AssociationAdminAccessResponse>(Grpc.Core.MethodType.Unary,
                "bizconnect.iam.v1.IamTenantAccess",action,
                Grpc.Core.Marshallers.Create<BizConnect.Contracts.Iam.V1.AssociationAdminAccessRequest>(value=>Google.Protobuf.MessageExtensions.ToByteArray(value),BizConnect.Contracts.Iam.V1.AssociationAdminAccessRequest.Parser.ParseFrom),
                Grpc.Core.Marshallers.Create<BizConnect.Contracts.Iam.V1.AssociationAdminAccessResponse>(value=>Google.Protobuf.MessageExtensions.ToByteArray(value),BizConnect.Contracts.Iam.V1.AssociationAdminAccessResponse.Parser.ParseFrom));
            using var call=invoker.AsyncUnaryCall(method,null,new Grpc.Core.CallOptions(metadata,DateTime.UtcNow.AddSeconds(5)),request);
            return await call.ResponseAsync;
        }
        Assert.True((await Execute("PrepareAssociationAdminAccess",headers)).Succeeded);
        request.CommandId=Guid.NewGuid().ToString("D");request.LifecycleVersion=2;
        Assert.True((await Execute("ActivateAssociationAdminAccess",headers)).Succeeded);
        request.CommandId=Guid.NewGuid().ToString("D");request.LifecycleVersion=3;
        Assert.True((await Execute("RevokeAssociationAdminAccess",headers)).Succeeded);
        await using var db=fixture.CreateContext();Assert.False(await db.AccountRoleAssignments.AnyAsync(x=>x.AccountId==account && x.Status==RoleAssignmentStatus.ACTIVE));
        var wrong=new Grpc.Core.Metadata { {"authorization","Bearer "+Token(key,Guid.NewGuid())} };
        var error=await Assert.ThrowsAsync<Grpc.Core.RpcException>(async ()=>await Execute("ActivateAssociationAdminAccess",wrong));
        Assert.Equal(Grpc.Core.StatusCode.PermissionDenied,error.StatusCode);
    }
}
