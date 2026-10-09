using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Infrastructure.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class UserIdentityAssertions
{
    public async Task ValidateLocalJwtAndLiveIamAuthority()
    {
        using var key = RSA.Create(2048); using var wrong = RSA.Create(2048);
        var account = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var values = new Dictionary<string,string?> {
            ["BillingUserAuthentication:Issuer"] = "https://localhost:5100", ["BillingUserAuthentication:Audience"] = "bizconnect.local",
            ["BillingUserAuthentication:KeyId"] = "iam-development-v1", ["BillingUserAuthentication:PublicKeyPem"] = key.ExportSubjectPublicKeyInfoPem(),
            ["BillingUserAuthentication:IamBaseUrl"] = "https://localhost:5100" };
        var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        context.HttpContext.Request.QueryString = new("?iamScopeType=TENANT&iamScopeId=" + tenant);
        using var handler = new IamDouble(account, tenant); using var http = new HttpClient(handler);
        var verifier = new IamBillingIdentityVerifier(http, new ConfigurationBuilder().AddInMemoryCollection(values).Build(), context);
        string Token(string issuer="https://localhost:5100", string audience="bizconnect.local", string kid="iam-development-v1", string algorithm=SecurityAlgorithms.RsaSha256, RSA? signer=null, int age=0, string? sid=null)
        {
            var now=DateTimeOffset.UtcNow.AddSeconds(age).ToUnixTimeSeconds();
            return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor {
                SigningCredentials=new(new RsaSecurityKey(signer??key){KeyId=kid},algorithm),
                Claims=new Dictionary<string,object> { ["iss"]=issuer,["aud"]=audience,["sub"]=account.ToString(),["sid"]=sid??Guid.NewGuid().ToString(),
                    ["sst"]=Guid.NewGuid().ToString(),["jti"]=Guid.NewGuid().ToString(),["iat"]=now,["nbf"]=now,["exp"]=now+900,["amr"]="pwd",["mfa"]=true } });
        }
        var identity=await verifier.VerifyAsync(Token(),default); Assert.Equal(account,identity!.AccountId); Assert.Equal(tenant,identity.ScopeId);
        var actor=new BillingActor(); actor.SetVerifiedIdentity(identity); actor.Association(tenant);
        Assert.Equal(403,Assert.Throws<BillingException>(()=>actor.Association(Guid.NewGuid())).Status);
        Assert.Equal(2,handler.Calls); Assert.Equal("https",handler.LastUri!.Scheme);
        var calls=handler.Calls;
        foreach(var token in new[]{Token(issuer:"wrong"),Token(audience:"wrong"),Token(kid:"unknown"),Token(signer:wrong),Token(age:-1800),Token(age:1000),Token(algorithm:SecurityAlgorithms.RsaSha512),Token(sid:"not-guid"),"eyJhbGciOiJub25lIn0.e30."})
            Assert.Null(await verifier.VerifyAsync(token,default));
        Assert.Equal(calls,handler.Calls); // Invalid signatures never reach IAM.
        foreach(var kind in new[]{"CUSTOM","UNIT","BUSINESS_OWNER"}) {
            handler.Role=kind=="BUSINESS_OWNER"?kind:"ASSOCIATION_ADMIN";handler.Kind=kind=="CUSTOM"?"CUSTOM":"SYSTEM";
            if(kind=="UNIT"){context.HttpContext.Request.QueryString=new("?iamScopeType=UNIT&iamScopeId="+tenant);handler.Scope="UNIT";}
            else {context.HttpContext.Request.QueryString=new("?iamScopeType=TENANT&iamScopeId="+tenant);handler.Scope="TENANT";}
            actor.SetVerifiedIdentity((await verifier.VerifyAsync(Token(),default))!);Assert.Equal(403,Assert.Throws<BillingException>(()=>actor.Association(tenant)).Status);
        }
        handler.Scope="TENANT";handler.Role="ASSOCIATION_ADMIN";handler.Kind="SYSTEM";
        context.HttpContext.Request.QueryString=new("?iamScopeType=TENANT&iamScopeId="+tenant);
        handler.Response=HttpStatusCode.Unauthorized;Assert.Null(await verifier.VerifyAsync(Token(),default)); // Revoked session is denied live.
        handler.Response=HttpStatusCode.OK;handler.Active=false;Assert.Null(await verifier.VerifyAsync(Token(),default));
        handler.Active=true;handler.WrongAccount=true;Assert.Null(await verifier.VerifyAsync(Token(),default));handler.WrongAccount=false;
        handler.Response=HttpStatusCode.ServiceUnavailable;
        Assert.Equal("IAM_DEPENDENCY_UNAVAILABLE",(await Assert.ThrowsAsync<BillingException>(()=>verifier.VerifyAsync(Token(),default))).Code);
        handler.Response=HttpStatusCode.OK;
        context.HttpContext.Request.Headers["X-Role"]="SUPER_ADMIN";context.HttpContext.Request.Headers["X-Tenant-Id"]=Guid.NewGuid().ToString();
        Assert.Equal("ASSOCIATION_ADMIN",(await verifier.VerifyAsync(Token(),default))!.RoleCode);
        context.HttpContext.Request.QueryString=new("?iamScopeType=TENANT&iamScopeId="+tenant+"&iamScopeId="+Guid.NewGuid());
        Assert.Null(await verifier.VerifyAsync(Token(),default));
        context.HttpContext.Request.QueryString=new("?iamScopeType=TENANT&iamScopeId="+tenant);
        values["BillingUserAuthentication:PublicKeyPem"]=wrong.ExportSubjectPublicKeyInfoPem();
        var rotated=new IamBillingIdentityVerifier(http,new ConfigurationBuilder().AddInMemoryCollection(values).Build(),context);
        Assert.Null(await rotated.VerifyAsync(Token(),default));
        Assert.NotNull(await rotated.VerifyAsync(Token(signer:wrong),default));
        values["BillingUserAuthentication:PublicKeyPem"]=key.ExportRSAPrivateKeyPem();
        var invalid=new IamBillingIdentityVerifier(http,new ConfigurationBuilder().AddInMemoryCollection(values).Build(),context);
        Assert.Equal("TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED",(await Assert.ThrowsAsync<BillingException>(()=>invalid.VerifyAsync(Token(),default))).Code);
    }
    private sealed class IamDouble(Guid account, Guid tenant):HttpMessageHandler
    {
        public int Calls; public Uri? LastUri; public HttpStatusCode Response=HttpStatusCode.OK;
        public bool Active=true,WrongAccount;public string Role="ASSOCIATION_ADMIN",Kind="SYSTEM",Scope="TENANT";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable){Version=HttpVersion.Version20});

            Calls++;LastUri=request.RequestUri;Assert.Equal("Bearer",request.Headers.Authorization!.Scheme);
            object payload=request.RequestUri!.AbsolutePath.EndsWith("permissions",StringComparison.Ordinal)
                ? new {scopeType=Scope,scopeId=tenant,roles=new[]{new{code=Role,type=Kind}},permissions=Array.Empty<string>(),mfaVerified=true}
                : new {accountId=WrongAccount?Guid.NewGuid():account,status=Active?"ACTIVE":"INACTIVE",emailVerifiedAt=DateTimeOffset.UtcNow};
            return Task.FromResult(new HttpResponseMessage(Response){Content=JsonContent.Create(payload)});
        }
    }
}