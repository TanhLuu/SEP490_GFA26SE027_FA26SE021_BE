using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Infrastructure.External;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Infrastructure;

/// <summary>The lifecycle sweep takes a voter list at a session's start time with no signed-in user. The private
/// client must still sign the tenant-bound company-membership lookup there, while every other user-bound lookup keeps
/// refusing an anonymous caller.</summary>
public sealed class CommunityPrivateClientTests
{
    private static readonly Guid Tenant = Guid.Parse("4f1c2d3e-5a6b-4c7d-8e9f-0a1b2c3d4e5f");

    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "community-event-service";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static CommunityPrivateClient Client(ClaimsPrincipal user)
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CompanyMembership:BaseUrl"] = "https://company.internal/",
            ["CompanyMembership:AllowedAuthority"] = "company.internal",
            ["CommunityLookupServiceAuthentication:Issuer"] = "community-event-service",
            ["CommunityLookupServiceAuthentication:KeyId"] = "community-test",
            ["CommunityLookupServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        return new CommunityPrivateClient(new HttpClient(), new HttpContextAccessor(), config, new Environment(),
            new ClaimsCurrentActor(user), TimeProvider.System);
    }

    private static ClaimsPrincipal Member(Guid tenant) => new(new ClaimsIdentity(
    [
        new Claim("sub", Guid.NewGuid().ToString("D")),
        new Claim("tenant_id", tenant.ToString("D"))
    ], "test"));

    [Fact]
    public void VotingEligibilityContext_WithoutUser_SignsTenantBoundCompanyLookup()
    {
        var (endpoint, token) = Client(new ClaimsPrincipal()).GetVotingEligibilityContext(Tenant);

        Assert.Equal(new Uri("https://company.internal/"), endpoint);
        var jwt = new JsonWebToken(token);
        Assert.Equal("company-membership-service", Assert.Single(jwt.Audiences));
        Assert.Equal(Tenant.ToString("D"), jwt.GetClaim("tenant_id").Value);
        Assert.Equal("community.lookup.read", jwt.GetClaim("scope").Value);
        Assert.Equal("community-event-service", jwt.GetClaim("service").Value);
    }

    [Fact]
    public void VotingEligibilityContext_EmptyTenant_IsForbidden()
        => Assert.Throws<ForbiddenException>(() => Client(new ClaimsPrincipal()).GetVotingEligibilityContext(Guid.Empty));

    [Fact]
    public void GrpcContext_WithoutUser_IsStillForbidden()
        => Assert.Throws<ForbiddenException>(() => Client(new ClaimsPrincipal()).GetGrpcContext(Tenant, "company-membership-service"));

    [Fact]
    public void GrpcContext_UserOfAnotherAssociation_IsStillForbidden()
        => Assert.Throws<ForbiddenException>(() => Client(Member(Guid.NewGuid())).GetGrpcContext(Tenant, "company-membership-service"));

    [Fact]
    public void GrpcContext_UserOfThisAssociation_SignsTheSameLookup()
    {
        var (endpoint, token) = Client(Member(Tenant)).GetGrpcContext(Tenant, "company-membership-service");

        Assert.Equal(new Uri("https://company.internal/"), endpoint);
        Assert.Equal(Tenant.ToString("D"), new JsonWebToken(token).GetClaim("tenant_id").Value);
    }
}
