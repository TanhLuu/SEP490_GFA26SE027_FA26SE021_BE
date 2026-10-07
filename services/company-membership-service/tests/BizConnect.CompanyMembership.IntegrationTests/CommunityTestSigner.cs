using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
namespace BizConnect.CompanyMembership.IntegrationTests;
internal sealed class CommunityTestSigner : IDisposable
{
    private readonly RSA key = RSA.Create(2048);
    public Dictionary<string,string> Settings => new() { ["CommunityLookupAuthentication:Issuer"]="https://community.tests", ["CommunityLookupAuthentication:KeyId"]="community-tests", ["CommunityLookupAuthentication:PublicKeyPem"]=key.ExportSubjectPublicKeyInfoPem() };
    public string Token(Guid tenant, string audience, string scope="community.lookup.read", string subject="community-event-service", bool user=false)
    {
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims=new Dictionary<string,object> { ["sub"]=subject,["service"]=subject,["scope"]=scope,["tenant_id"]=tenant.ToString("D"),["jti"]=Guid.NewGuid().ToString("D"),["iat"]=now,["nbf"]=now,["exp"]=now+120 };
        if(user) claims["sid"]=Guid.NewGuid().ToString();
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation=false }.CreateToken(new SecurityTokenDescriptor { Issuer="https://community.tests",Audience=audience,Claims=claims,SigningCredentials=new(new RsaSecurityKey(key){KeyId="community-tests"},SecurityAlgorithms.RsaSha256) });
    }
    public void Dispose()=>key.Dispose();
}
