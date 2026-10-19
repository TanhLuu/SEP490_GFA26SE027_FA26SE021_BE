using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using BizConnect.B2BNetworking.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace BizConnect.B2BNetworking.API.Security;

public static class AuthenticationSetup
{
    public static IServiceCollection AddTrustedAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentActor, HttpCurrentActor>();
        services.AddSingleton<MessagingActorMapper>();
        services.AddSingleton<BizConnect.B2BNetworking.Application.Messaging.IRealtimeActorMapper>(s => s.GetRequiredService<MessagingActorMapper>());
        services.AddHttpClient<IamUserAuthority>(client => client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddAuthentication("IAM").AddScheme<AuthenticationSchemeOptions, IamAuthentication>("IAM", _ => { });
        services.AddAuthorization();
        return services;
    }
}

// IAM JWTs contain session identity, never business role/scope. Only live IAM responses
// supply these request-local claims; no forwarding header or JWT role claim is projected.
public sealed class IamAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IamUserAuthority iam) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null) return AuthenticateResult.NoResult();
        var headers = Request.Headers.Authorization;
        var raw = headers.Count == 1 ? headers[0] : null;
        if (headers.Count == 0 && Request.Path.StartsWithSegments("/hubs/b2b-messages") &&
            Request.Query.TryGetValue("access_token", out var tokens) && tokens.Count == 1) raw = "Bearer " + tokens[0];
        if (raw is null) return AuthenticateResult.NoResult();
        if (!AuthenticationHeaderValue.TryParse(raw, out var header) || header.Scheme != "Bearer" ||
            string.IsNullOrWhiteSpace(header.Parameter) || header.Parameter.Length > 8192 || header.Parameter.Any(char.IsWhiteSpace))
            return AuthenticateResult.Fail("Invalid authentication.");
        try
        {
            var claims = await iam.ProjectAsync(header.Parameter, Request.Path, Context.RequestAborted);
            var expiration = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(header.Parameter).ValidTo;
            return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)),
                new AuthenticationProperties { ExpiresUtc = new DateTimeOffset(expiration, TimeSpan.Zero) }, Scheme.Name));
        }
        catch (RequestFailure error) { return AuthenticateResult.Fail(error.Message ?? "Invalid authentication."); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return AuthenticateResult.Fail("Invalid authentication."); }
    }
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Response.HasStarted) return;
        Response.Headers.WWWAuthenticate = "Bearer";
        try
        {
            await Results.Problem(statusCode: 401, title: "UNAUTHORIZED", extensions: new Dictionary<string, object?> { ["code"] = "UNAUTHORIZED" }).ExecuteAsync(Context);
        }
        catch { }
    }
}
public sealed class HttpCurrentActor(IHttpContextAccessor accessor) : PrincipalCurrentActor(accessor.HttpContext?.User);
public sealed class MessagingActorMapper : BizConnect.B2BNetworking.Application.Messaging.IRealtimeActorMapper
{
    public ICurrentActor Map(ClaimsPrincipal? principal) => new PrincipalCurrentActor(principal);
}
public class PrincipalCurrentActor(ClaimsPrincipal? user) : ICurrentActor
{
    private string? Read(string name)
    {
        if (user?.Identity?.IsAuthenticated != true) return null;
        var values = user.FindAll(name).Select(x => x.Value).ToArray();
        return values.Length == 1 ? values[0] : null;
    }
    private Guid? Id(string name) => Guid.TryParse(Read(name), out var id) && id != Guid.Empty ? id : null;
    public Guid? AccountId => Id("sub");
    public string? Role => Read("b2b.role");
    public string? ScopeType => Read("b2b.scope");
    public Guid? TenantId => Id("b2b.tenant");
    public Guid? CompanyId => Id("b2b.company");
    public IReadOnlySet<string> Permissions => user?.Identity?.IsAuthenticated != true ? new HashSet<string>() :
        user.FindAll("b2b.permission").Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
}
