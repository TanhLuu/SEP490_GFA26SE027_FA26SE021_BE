using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantAccountTicketTests
{
    private sealed class Clock : TimeProvider
    { public DateTimeOffset Now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
    private static IConfiguration Config(RSA rsa) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
        ["AiServiceAuthentication:Issuer"]="https://issuer.test", ["AiServiceAuthentication:KeyId"]="company",
        ["AiServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem() }).Build();

    [Fact]
    public async Task TicketBindsTenantActorCompany_HidesTokenAndExpiresInTwoMinutes()
    {
        using var rsa=RSA.Create(2048);var clock=new Clock();var tickets=new AiAssistantAccountTickets(Config(rsa),clock);
        var tenant=Guid.NewGuid();var actor=Guid.NewGuid();var company=Guid.NewGuid();
        var grant=tickets.Create(tenant,actor,company);
        var scope=await tickets.VerifyAsync(grant.Ticket);
        Assert.Equal(new AiAssistantAccountTicketScope(tenant,actor,company),scope);
        Assert.DoesNotContain(grant.Ticket,grant.ToString());
        clock.Now=clock.Now.AddSeconds(121);
        Assert.Equal(401,(await Assert.ThrowsAsync<BusinessException>(()=>tickets.VerifyAsync(grant.Ticket))).Status);
    }

    [Fact]
    public async Task ForeignKeyAndTamperingCannotReadAnAccount()
    {
        using var rsa=RSA.Create(2048);using var foreign=RSA.Create(2048);var clock=new Clock();
        var tickets=new AiAssistantAccountTickets(Config(rsa),clock);
        var token=tickets.Create(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()).Ticket;
        await Assert.ThrowsAsync<BusinessException>(()=>new AiAssistantAccountTickets(Config(foreign),clock).VerifyAsync(token));
        var parts=token.Split('.');parts[1]=(parts[1][0]=='a'?'b':'a')+parts[1][1..];
        await Assert.ThrowsAsync<BusinessException>(()=>tickets.VerifyAsync(string.Join('.',parts)));
    }

    [Theory]
    [InlineData("ai-service","bizconnect-account-read+jwt","assistant.account.read")]
    [InlineData("company-assistant-account-read","JWT","assistant.account.read")]
    [InlineData("company-assistant-account-read","bizconnect-account-read+jwt","assistant.account.write")]
    public async Task OtherTokenAudiencesTypesAndScopesCannotBecomeToolCapabilities(string audience,string type,string purpose)
    {
        using var rsa=RSA.Create(2048);var clock=new Clock();var now=clock.Now.ToUnixTimeSeconds();
        var token=new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation=false }.CreateToken(new SecurityTokenDescriptor {
            Issuer="https://issuer.test",Audience=audience,TokenType=type,
            Claims=new Dictionary<string,object> { ["sub"]="company-membership-service",["scope"]=purpose,
                ["tenant_id"]=Guid.NewGuid().ToString(),["actor_id"]=Guid.NewGuid().ToString(),["company_id"]=Guid.NewGuid().ToString(),
                ["nbf"]=now,["iat"]=now,["exp"]=now+120 },
            SigningCredentials=new(new RsaSecurityKey(rsa) { KeyId="company",CryptoProviderFactory=new() { CacheSignatureProviders=false } },SecurityAlgorithms.RsaSha256)
        });
        await Assert.ThrowsAsync<BusinessException>(()=>new AiAssistantAccountTickets(Config(rsa),clock).VerifyAsync(token));
    }
}
