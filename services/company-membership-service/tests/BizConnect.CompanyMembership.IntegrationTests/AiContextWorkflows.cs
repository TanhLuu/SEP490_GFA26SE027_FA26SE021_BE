using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class AiContextWorkflows(PostgreSqlFixture fixture)
{
    private sealed class Capture : IAiMembershipProjectionClient
    {
        public List<AiMembershipSnapshot> Rows { get; } = [];
        public Task SendAsync(AiMembershipSnapshot snapshot, CancellationToken ct) { Rows.Add(snapshot); return Task.CompletedTask; }
    }
    [Fact]
    public async Task ExistingMembershipBootstrapPublicPrivacyPagingTenantAndLifecycle()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var tenant = Guid.NewGuid(); var other = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        var company = new Company { CompanyId = Guid.NewGuid(), TaxId = "sync-only", LegalName = "PRIVATE-LEGAL", DisplayName = "Public ERP",
            Description = "Public description", Status = CompanyStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = tenant, Code = "SYNC", Name = "Fixture", Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var otherPackage = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = other, Code = "SYNC", Name = "Fixture", Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var membership = new Membership { MembershipId = Guid.NewGuid(), CompanyId = company.CompanyId, TenantId = tenant, PackageId = package.PackageId,
            Status = MembershipStatus.ACTIVE, SourceType = MembershipSourceType.ADMIN_IMPORT, CreatedAt = now, UpdatedAt = now };
        var foreign = new Membership { MembershipId = Guid.NewGuid(), CompanyId = company.CompanyId, TenantId = other, PackageId = otherPackage.PackageId,
            Status = MembershipStatus.SUSPENDED, SourceType = MembershipSourceType.ADMIN_IMPORT, CreatedAt = now, UpdatedAt = now };
        await using var db = database.OpenContext();
        db.AddRange(company,package,otherPackage,membership,foreign,
            new CompanyVisibilityPolicy { VisibilityPolicyId=Guid.NewGuid(),CompanyId=company.CompanyId,ResourceType=VisibilityResourceType.PROFILE,VisibilityLevel=VisibilityLevel.PUBLIC,UpdatedAt=now },
            new CompanyCapability { CapabilityId=Guid.NewGuid(),CompanyId=company.CompanyId,Name="ERP",Description="Public",VisibilityLevel=VisibilityLevel.PUBLIC,Status=ProfileItemStatus.ACTIVE,CreatedAt=now,UpdatedAt=now },
            new CompanyCapability { CapabilityId=Guid.NewGuid(),CompanyId=company.CompanyId,Name="PRIVATE-CAPABILITY",Description="Private",VisibilityLevel=VisibilityLevel.PRIVATE,Status=ProfileItemStatus.ACTIVE,CreatedAt=now,UpdatedAt=now });
        await db.SaveChangesAsync();
        var source = new AiMembershipSnapshotSource(db); var capture = new Capture(); var sync = new AiContextSync(source,capture);
        var first = await sync.RunAsync(tenant,1,1,1,default);
        Assert.Equal(1,first.Sent); Assert.Equal(2,first.NextPage);
        Assert.Null((await sync.RunAsync(tenant,2,1,1,default)).NextPage);
        await sync.RunAsync(tenant,1,50,1,default);
        Assert.Equal(capture.Rows[0],capture.Rows[1] with { Industries=capture.Rows[0].Industries,Capabilities=capture.Rows[0].Capabilities,Products=capture.Rows[0].Products });
        var row = capture.Rows[0]; Assert.Equal(tenant,row.TenantId); Assert.True(row.Eligible); Assert.Equal(new[]{"ERP"},row.Capabilities);
        Assert.DoesNotContain("PRIVATE",JsonSerializer.Serialize(row));
        var inactive = Assert.Single(await source.PageAsync(other,1,50,default));
        Assert.False(inactive.Eligible); Assert.Null(inactive.DisplayName); Assert.Empty(inactive.Capabilities);
        membership.Status = MembershipStatus.EXPIRED; await db.SaveChangesAsync();
        var expired = Assert.Single(await source.PageAsync(tenant,1,50,default));
        Assert.False(expired.Eligible); Assert.Equal(1,expired.MembershipVersion); Assert.Null(expired.Description);
        await Assert.ThrowsAsync<BusinessException>(() => sync.RunAsync(Guid.Empty,1,50,1,default));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private sealed class Wire(RSA rsa) : HttpMessageHandler
    {
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Calls++;
            Assert.Equal("/internal/ai/company-memberships",request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer",request.Headers.Authorization!.Scheme);
            var parts = request.Headers.Authorization.Parameter!.Split('.');
            static byte[] Decode(string s) => Convert.FromBase64String(s.Replace('-','+').Replace('_','/').PadRight((s.Length+3)/4*4,'='));
            Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0]+"."+parts[1]),Decode(parts[2]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
            using var claims = JsonDocument.Parse(Decode(parts[1]));
            Assert.Equal("company-membership-service",claims.RootElement.GetProperty("sub").GetString());
            Assert.Equal("ai-service",claims.RootElement.GetProperty("aud").GetString());
            Assert.Equal(120,claims.RootElement.GetProperty("exp").GetInt64()-claims.RootElement.GetProperty("iat").GetInt64());
            Assert.False(claims.RootElement.TryGetProperty("sid",out _));
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.True(body.RootElement.TryGetProperty("tenant_id",out _)); Assert.False(body.RootElement.TryGetProperty("TaxId",out _));
            return new(HttpStatusCode.OK) { Content = new StringContent("{}") };
        }
    }
    [Fact]
    public async Task TrustedProjectionSignerDestinationAllowlistAndMissingTrustFailClosed()
    {
        using var rsa = RSA.Create(2048); using var wire = new Wire(rsa);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["AiContext:BaseUrl"]="https://localhost:5901",["AiContext:AllowedAuthority"]="localhost:5901",
            ["AiServiceAuthentication:Issuer"]="controlled-company-authority",["AiServiceAuthentication:Audience"]="ai-service",
            ["AiServiceAuthentication:KeyId"]="controlled",["AiServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem() }).Build();
        using var client = new AiMembershipProjectionClient(new HttpClient(wire),config,TimeProvider.System);
        var row = new AiMembershipSnapshot(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),0,0,false,null,null,[],[],[]);
        await client.SendAsync(row,default); Assert.Equal(1,wire.Calls);
        config["AiContext:BaseUrl"]="https://unapproved.invalid";
        Assert.Equal("AI_SYNC_NOT_CONFIGURED",(await Assert.ThrowsAsync<BusinessException>(()=>client.SendAsync(row,default))).Code);
        config["AiContext:BaseUrl"]="http://localhost:5901";
        await Assert.ThrowsAsync<BusinessException>(()=>client.SendAsync(row,default));
        config["AiContext:BaseUrl"]="https://localhost:5901"; config["AiServiceAuthentication:PrivateKeyPem"]=rsa.ExportSubjectPublicKeyInfoPem();
        await Assert.ThrowsAsync<BusinessException>(()=>client.SendAsync(row,default)); Assert.Equal(1,wire.Calls);
    }
}
