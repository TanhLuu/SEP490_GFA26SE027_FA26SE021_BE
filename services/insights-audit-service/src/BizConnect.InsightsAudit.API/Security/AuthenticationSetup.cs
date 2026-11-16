using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
namespace BizConnect.InsightsAudit.API.Security;
public static class AuthenticationSetup
{
    public static IServiceCollection AddTrustedAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();services.AddScoped<ICurrentActor,HttpCurrentActor>();
        services.AddHttpClient<IamUserAuthority>(c=>c.Timeout=TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
        services.AddAuthentication("IAM").AddScheme<AuthenticationSchemeOptions,IamAuthentication>("IAM",_=>{});
        services.AddAuthorization();return services;
    }
}
public sealed class IamAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,
    UrlEncoder encoder,IamUserAuthority iam) : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if(Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)return AuthenticateResult.NoResult();
        var headers=Request.Headers.Authorization;if(headers.Count==0)return AuthenticateResult.NoResult();
        if(headers.Count!=1 || !AuthenticationHeaderValue.TryParse(headers[0],out var value) ||
            !string.Equals(value.Scheme,"Bearer",StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(value.Parameter) || value.Parameter.Length>8192 || value.Parameter.Any(char.IsWhiteSpace))return AuthenticateResult.Fail("Invalid authentication.");
        try { var claims=await iam.ProjectAsync(value.Parameter,Request.Path,Context.RequestAborted);
            return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims,Scheme.Name)),Scheme.Name));
        }catch(InsightsFailure e)when(e.Kind==BizConnect.InsightsAudit.Domain.Rules.InsightsFailureKind.Unauthenticated){return AuthenticateResult.Fail("Invalid authentication.");}
    }
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {Response.Headers.WWWAuthenticate="Bearer";return Results.Problem(statusCode:401,title:"UNAUTHORIZED",extensions:new Dictionary<string,object?>{{"code","UNAUTHORIZED"}}).ExecuteAsync(Context);}
}
public sealed class HttpCurrentActor(IHttpContextAccessor context) : ICurrentActor
{
    public string? IpAddress
    {
        get
        {
            var address = context.HttpContext?.Connection.RemoteIpAddress;
            return address?.IsIPv4MappedToIPv6 == true ? address.MapToIPv4().ToString() : address?.ToString();
        }
    }
    private ClaimsPrincipal? User=>context.HttpContext?.User;
    private string? Read(string key){var values=User?.Identity?.IsAuthenticated==true?User.FindAll(key).Select(x=>x.Value).ToArray():[];return values?.Length==1?values[0]:null;}
    private Guid? Id(string key)=>Guid.TryParse(Read(key),out var id)&&id!=Guid.Empty?id:null;
    public Guid? AccountId=>Id("sub");public Guid? TenantId=>Id("insights.tenant");public string? Role=>Read("insights.role");
    public IReadOnlySet<string> Permissions=>User?.Identity?.IsAuthenticated==true?User.FindAll("insights.permission").Select(x=>x.Value).ToHashSet(StringComparer.Ordinal):new HashSet<string>();
}
