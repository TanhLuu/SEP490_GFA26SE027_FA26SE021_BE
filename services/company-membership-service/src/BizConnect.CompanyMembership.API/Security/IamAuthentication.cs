using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.API.Security;
public sealed class IamAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IIamIdentity iam) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>()is not null)
            return AuthenticateResult.NoResult();
        if (!Request.Headers.ContainsKey("Authorization"))
            return AuthenticateResult.NoResult();
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) || !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(header.Parameter) || header.Parameter.Length > 8192 || header.Parameter.Any(char.IsWhiteSpace))
            return AuthenticateResult.Fail("Invalid authentication.");
        try
        {
            var account = await iam.AccountAsync(header.Parameter, Context.RequestAborted);
            var claims = new[]
            {
                new Claim("sub", account.AccountId.ToString()),
                new Claim("cm_verified_email", account.EmailVerified ? "true" : "false")
            };
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
        }
        // IAM being unavailable is not an invalid credential: answer 503 (exception handler) so clients keep the session.
        catch (BusinessException error)when (error.Status >= 500)
        {
            throw;
        }
        catch (BusinessException error)
        {
            return AuthenticateResult.Fail(error.Message ?? "Invalid authentication.");
        }
        catch (Exception ex)when (ex is not OperationCanceledException)
        {
            return AuthenticateResult.Fail("Invalid authentication.");
        }
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Response.HasStarted)
            return;
        Response.Headers.WWWAuthenticate = "Bearer";
        try
        {
            await Results.Problem(statusCode: 401, title: "UNAUTHORIZED", extensions: new Dictionary<string, object?> { ["code"] = "UNAUTHORIZED" }).ExecuteAsync(Context);
        }
        catch
        {
        }
    }
}

public sealed class BusinessActor(IHttpContextAccessor accessor, IIamIdentity iam) : IBusinessActor
{
    private HttpContext Context => accessor.HttpContext ?? throw new BusinessException(401, "UNAUTHORIZED");
    public Guid AccountId => Guid.TryParse(Context.User.FindFirstValue("sub"), out var id) ? id : throw new BusinessException(401, "UNAUTHORIZED");

    public Task ApplicantAsync(CancellationToken ct)
    {
        Rules.Require(Context.User.Identity?.IsAuthenticated == true, 401, "UNAUTHORIZED");
        Rules.Require(Context.User.FindFirstValue("cm_verified_email") == "true", 403, "VERIFIED_EMAIL_REQUIRED");
        return Task.CompletedTask;
    }

    public async Task<bool> OwnsCompanyAsync(CancellationToken ct)
    {
        await ApplicantAsync(ct);
        var bearer = AuthenticationHeaderValue.Parse(Context.Request.Headers.Authorization!).Parameter!;
        return await iam.HasCompanyAccessAsync(bearer, ct);
    }

    private async Task RequireRoleAsync(string role, string scope, Guid? id, CancellationToken ct)
    {
        await ApplicantAsync(ct);
        var bearer = AuthenticationHeaderValue.Parse(Context.Request.Headers.Authorization!).Parameter!;
        var result = await iam.ScopeAsync(bearer, scope, id, ct);
        Rules.Require(result.Roles.Any(x => x.Type == "SYSTEM" && x.Code == role), 403, "SYSTEM_ROLE_SCOPE_REQUIRED");
    }

    public Task SuperAdminAsync(CancellationToken ct) => RequireRoleAsync("SUPER_ADMIN", "PLATFORM", null, ct);
    public Task OwnerAsync(Guid companyId, CancellationToken ct) => RequireRoleAsync("BUSINESS_OWNER", "COMPANY", companyId, ct);
    public Task AssociationAsync(Guid tenantId, CancellationToken ct)
    {
        Rules.Require(tenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        // No delegated membership permission identifiers exist in the audited IAM catalog.
        // CUSTOM staff and SUPER_ADMIN must not inherit Association membership administration.
        return RequireRoleAsync("ASSOCIATION_ADMIN", "TENANT", tenantId, ct);
    }

    public async Task CompanyNameReaderAsync(Guid tenantId, CancellationToken ct)
    {
        Rules.Require(tenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        await ApplicantAsync(ct);
        var bearer = AuthenticationHeaderValue.Parse(Context.Request.Headers.Authorization!).Parameter!;
        var result = await iam.ScopeAsync(bearer, "TENANT", tenantId, ct);
        var admin = result.Roles.Any(x => x.Type == "SYSTEM" && x.Code == "ASSOCIATION_ADMIN");
        var staff = result.Roles.Any(x => x.Type == "CUSTOM") && result.Permissions?.Any(NamePermissions.Contains) == true;
        Rules.Require(admin || staff, 403, "COMPANY_NAME_READER_REQUIRED");
    }

    /// <summary>IAM permissions whose lists show a company to association staff: fee invoices (the payer) and support requests (the sender).</summary>
    private static readonly string[] NamePermissions = ["BILLING_INVOICE_READ", "TENANT_SUPPORT_READ"];
}
