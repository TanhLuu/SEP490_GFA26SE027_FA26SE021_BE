using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

// Assertion group called by an existing workflow; no additional discovery.
public sealed class IamJwtAssertions
{
    public async Task SignatureClaimsRotationAndMissingTrust()
    {
        using var key = RSA.Create(2048); using var other = RSA.Create(2048);
        var account = Guid.NewGuid();
        var values = new Dictionary<string,string?>
        {
            ["CompanyUserAuthentication:Issuer"]="https://localhost:5100", ["CompanyUserAuthentication:Audience"]="bizconnect.local",
            ["CompanyUserAuthentication:KeyId"]="iam-development-v1", ["CompanyUserAuthentication:PublicKeyPem"]=key.ExportSubjectPublicKeyInfoPem()
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var validator = new IamTokenValidator(config);
        string Token(string issuer="https://localhost:5100", string audience="bizconnect.local", string kid="iam-development-v1",
            string algorithm=SecurityAlgorithms.RsaSha256, RSA? signer=null, int age=0, string? session=null)
        {
            var now=DateTimeOffset.UtcNow.AddSeconds(age).ToUnixTimeSeconds();
            return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                SigningCredentials=new(new RsaSecurityKey(signer??key){KeyId=kid},algorithm),
                Claims=new Dictionary<string,object>{["iss"]=issuer,["aud"]=audience,["sub"]=account.ToString(),["sid"]=session??Guid.NewGuid().ToString(),
                    ["sst"]=Guid.NewGuid().ToString(),["jti"]=Guid.NewGuid().ToString(),["iat"]=now,["nbf"]=now,["exp"]=now+900,["amr"]="pwd",["mfa"]=true}
            });
        }
        Assert.Equal(account,await validator.AccountAsync(Token(),default));
        foreach(var token in new[]{Token(issuer:"wrong"),Token(audience:"company-invented"),Token(kid:"unknown"),Token(signer:other),
            Token(algorithm:SecurityAlgorithms.RsaSha512),Token(age:-1800),Token(age:1000),Token(session:"not-guid"),"eyJhbGciOiJub25lIn0.e30."})
            Assert.Equal(401,(await Assert.ThrowsAsync<BusinessException>(()=>validator.AccountAsync(token,default))).Status);
        config["CompanyUserAuthentication:PublicKeyPem"]=other.ExportSubjectPublicKeyInfoPem();config["CompanyUserAuthentication:KeyId"]="rotated";
        Assert.Equal(401,(await Assert.ThrowsAsync<BusinessException>(()=>validator.AccountAsync(Token(),default))).Status);
        Assert.Equal(account,await validator.AccountAsync(Token(kid:"rotated",signer:other),default));
        config["CompanyUserAuthentication:PublicKeyPem"]=other.ExportRSAPrivateKeyPem();
        Assert.Equal("TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED",(await Assert.ThrowsAsync<BusinessException>(()=>validator.AccountAsync(Token(),default))).Code);
        config["CompanyUserAuthentication:PublicKeyPem"]=null;
        Assert.Equal(503,(await Assert.ThrowsAsync<BusinessException>(()=>validator.AccountAsync(Token(),default))).Status);
        using var cancelled=new CancellationTokenSource();cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>validator.AccountAsync(Token(),cancelled.Token));
    }
}
